using DSPCore;
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MoreMegaStructure
{
    public class WarpArrayData
    {
        public int starIndex;
        public VectorLF3 uPos;
        public double radius;
        public double squaredRadius;
        public double tripEnergyCostRatio;
    }

    public class WarpArray
    {
        // 配置项常数
        public static bool enabled = true;
        public static double radiusEnergyPowIndex = 0.666666667;
        public static int radiusEnergyDivisor = 200000;
        public static long tripCostEnergyDivisor = 2000000000;
        public const float warpSpeedInWarpField = 250 * 60 * 40000;
        public const float sailSpeedInWarpField = 400 * 500;
        public const float fixedSailSpeedInOtherMods = 400 * 100;
        public static bool fixSailSpeed = false;

        // 运行时更新系数 无需存档
        public static List<WarpArrayData> arrays;
        public static int[] starIsInWhichWarpArray;
        public static double[] tripEnergyCostRatioByStarIndex; // 根据星系是否处在折跃场范围内，降低该星系出发的飞船的能量消耗

        private static bool registered;

        /// <summary>
        /// 向 DSPCore 登记折跃场的运输船速度、航程能耗与星图入口。
        /// </summary>
        public static void Register(ModContext mod)
        {
            if (mod == null)
                throw new ArgumentNullException(nameof(mod));
            if (arrays == null)
                InitBeforeLoad();
            if (registered)
                return;
            registered = true;

            LogisticShipBugCompat.Register(mod);

            // 速度修饰器在每艘船循环开头执行，核心会用它重算曲速条件与加速度中间变量。
            // clampBoundaryOvershoot 用于避免折跃场内的高曲速让物流船越过目标边界。
            mod.RegisterLogisticsShipModifier(
                "warp-field",
                ApplyShipSpeedModifier,
                priority: 0,
                clampBoundaryOvershoot: true,
                isEnabled: () => fixSailSpeed || enabled && arrays.Count > 0);
            mod.RegisterLogisticsTripEnergyModifier(
                "warp-field-trip-energy",
                ApplyTripEnergyModifier,
                priority: 0,
                isEnabled: () => enabled && arrays != null && arrays.Count > 0);

            mod.RegisterStarmapToggle("warp-field-circles", "折跃场范围显示", UIWarpArray.SetShowWarpFieldCircle);
            mod.RegisterStarmapCursorInfo("warp-field-cursor", UIWarpArray.FormatCursorInfo);
            Logistics.Refresh();
        }

        public static void InitBeforeLoad()
        {
            arrays = new List<WarpArrayData>();
            ResetStarTables(GameMain.galaxy != null ? GameMain.galaxy.starCount : 0);

            if (!Multiplayer.IsClient) fixSailSpeed = LogisticShipBugCompat.Enabled;
        }

        private static void ResetStarTables(int starCount)
        {
            if (starCount < 0)
                starCount = 0;
            starIsInWhichWarpArray = new int[starCount];
            tripEnergyCostRatioByStarIndex = new double[starCount];
            for (int i = 0; i < starCount; i++)
            {
                tripEnergyCostRatioByStarIndex[i] = 1;
                starIsInWhichWarpArray[i] = -1;
            }
        }

        public static void OnGalaxyTick(long time)
        {
            if (Multiplayer.IsClient || !enabled || arrays.Count == 0 || GameMain.galaxy == null) return;
            using var sample = MmsProfiler.Sample(MmsProfiler.Warp);
            UpdateSectorTripCostRatio(time);
            if (time % 60 == 44) UpdateWarpArrayDatas();
        }

        public static void CheckSectorWarpArrays()
        {
            if (Multiplayer.IsClient) return;
            if (arrays == null)
                arrays = new List<WarpArrayData>();
            int starCount = GameMain.galaxy != null ? GameMain.galaxy.starCount : 0;
            if (starIsInWhichWarpArray.Length != starCount) ResetStarTables(starCount);
            DysonSphere[] spheres = GameMain.data != null ? GameMain.data.dysonSpheres : null;
            List<WarpArrayData> next = new List<WarpArrayData>();
            for (int starIndex = 0; starIndex < starCount; starIndex++)
            {
                if (MoreMegaStructure.GetMegaType(starIndex) != (int)EMegaType.WarpArray)
                    continue;
                DysonSphere sphere = spheres != null && starIndex < spheres.Length ? spheres[starIndex] : null;
                if (sphere == null)
                    continue;

                WarpArrayData data = new WarpArrayData();
                data.starIndex = starIndex;
                data.uPos = GameMain.galaxy.stars[starIndex].uPosition;
                data.radius = GetRadiusByEnergyPerFrame(sphere.energyGenCurrentTick);
                data.tripEnergyCostRatio = GetTripEnergyCostRatioByEnergyPerFrame(sphere.energyGenCurrentTick);
                data.squaredRadius = data.radius * data.radius;
                next.Add(data);
            }

            next.Sort((a, b) => a.tripEnergyCostRatio.CompareTo(b.tripEnergyCostRatio));
            ReplaceArrays(next);
        }

        internal static WarpArrayData RemoteField(DysonSphere sphere)
        {
            if (Multiplayer.IsClient)
                foreach (var field in arrays) if (field.starIndex == sphere.starData.index) return field;
            return null;
        }

        internal static void ReplaceArrays(List<WarpArrayData> next)
        {
            bool changed;
            lock (arrays)
            {
                changed = !SameArrays(arrays, next);
                if (changed)
                {
                    arrays.Clear();
                    arrays.AddRange(next);
                }
            }
            if (!changed)
                return;
            ApplyArraysChanged();
        }

        private static bool SameArrays(List<WarpArrayData> current, List<WarpArrayData> next)
        {
            if (current.Count != next.Count)
                return false;
            for (int i = 0; i < current.Count; i++)
            {
                if (current[i].starIndex != next[i].starIndex
                    || current[i].radius != next[i].radius
                    || current[i].tripEnergyCostRatio != next[i].tripEnergyCostRatio)
                    return false;
            }
            return true;
        }

        private static void ApplyArraysChanged()
        {
            RecomputeSectorCoverage();
            Logistics.Refresh();
        }

        public static void UpdateWarpArrayDatas()
        {
            if (Multiplayer.IsClient) return;
            List<WarpArrayData> list = arrays;
            if (list == null)
                return;
            bool reorder = false;
            DysonSphere[] spheres = GameMain.data != null ? GameMain.data.dysonSpheres : null;
            for (int i = 0; i < list.Count; i++)
            {
                int starIndex = list[i].starIndex;
                DysonSphere sphere = spheres != null && starIndex >= 0 && starIndex < spheres.Length ? spheres[starIndex] : null;
                if (sphere != null && MoreMegaStructure.GetMegaType(starIndex) == (int)EMegaType.WarpArray)
                {
                    list[i].uPos = GameMain.galaxy.stars[starIndex].uPosition;
                    list[i].radius = GetRadiusByEnergyPerFrame(sphere.energyGenCurrentTick);
                    list[i].tripEnergyCostRatio = GetTripEnergyCostRatioByEnergyPerFrame(sphere.energyGenCurrentTick);
                    list[i].squaredRadius = list[i].radius * list[i].radius;
                    if (i > 0 && list[i].tripEnergyCostRatio < list[i - 1].tripEnergyCostRatio) reorder = true;
                }
                else
                {
                    CheckSectorWarpArrays();
                    return;
                }
            }
            if (reorder)
            {
                list.Sort((a, b) => a.tripEnergyCostRatio.CompareTo(b.tripEnergyCostRatio));
                // 排序后 starIsInWhichWarpArray 中记录的列表下标会失效，需要立即重算覆盖关系。
                ApplyArraysChanged();
            }
        }

        public static void UpdateSectorTripCostRatio(long time)
        {
            if (GameMain.galaxy == null)
                return;
            int starCount = GameMain.galaxy.starCount;
            if (starIsInWhichWarpArray.Length != starCount) ResetStarTables(starCount);
            int phase = (int)(time % 60);
            int beginStarIndex = starCount * phase / 60;
            int endStarIndex = starCount * (phase + 1) / 60;
            for (int starIndex = beginStarIndex; starIndex < endStarIndex; starIndex++)
                UpdateStarCoverage(starIndex);
        }

        private static void RecomputeSectorCoverage()
        {
            int starCount = GameMain.galaxy != null ? GameMain.galaxy.starCount : 0;
            if (starIsInWhichWarpArray.Length != starCount) ResetStarTables(starCount);
            for (int starIndex = 0; starIndex < starCount; starIndex++)
                UpdateStarCoverage(starIndex);
        }

        private static void UpdateStarCoverage(int starIndex)
        {
            if (GameMain.galaxy == null || starIndex < 0 || starIndex >= GameMain.galaxy.starCount
                || starIndex >= tripEnergyCostRatioByStarIndex.Length || starIndex >= starIsInWhichWarpArray.Length)
                return;
            tripEnergyCostRatioByStarIndex[starIndex] = 1;
            starIsInWhichWarpArray[starIndex] = -1;
            List<WarpArrayData> list = arrays;
            if (list == null || list.Count == 0)
                return;
            VectorLF3 starUPos = GameMain.galaxy.stars[starIndex].uPosition;
            for (int i = 0; i < list.Count; i++) // 因为列表是有序的，所以最先找到的是能量最高的折跃场，因此是降低能量效果最好的，因此找到了就可以break
            {
                Vector3 disVector = starUPos - list[i].uPos;
                if (disVector.x * disVector.x + disVector.y * disVector.y + disVector.z * disVector.z < list[i].squaredRadius)
                {
                    tripEnergyCostRatioByStarIndex[starIndex] = list[i].tripEnergyCostRatio;
                    starIsInWhichWarpArray[starIndex] = i;
                    break;
                }
            }
        }

        private static void ApplyShipSpeedModifier(ref LogisticsShipSpeedContext context)
        {
            if (Multiplayer.IsClient) return;
            float sailSpeed = context.SailSpeed;
            float warpSpeed = context.WarpSpeed;
            if (fixSailSpeed && sailSpeed < fixedSailSpeedInOtherMods)
                sailSpeed = fixedSailSpeedInOtherMods;

            StationComponent station = context.Station;
            if (enabled && station != null)
            {
                // 巡航速度必须在核心重算曲速条件与加速度中间变量之前提高，否则飞船迟迟不进入曲速状态。
                if (IsStarCovered(station.planetId / 100 - 1) && sailSpeed < sailSpeedInWarpField)
                    sailSpeed = sailSpeedInWarpField;

                if (warpSpeed > 0 && warpSpeed < warpSpeedInWarpField && station.workShipDatas != null
                    && (uint)context.ShipIndex < (uint)station.workShipDatas.Length
                    && IsPositionInWarpField(station.workShipDatas[context.ShipIndex].uPos))
                    warpSpeed = warpSpeedInWarpField;
            }

            context.SailSpeed = sailSpeed;
            context.WarpSpeed = warpSpeed;
        }

        private static void ApplyTripEnergyModifier(ref LogisticsTripEnergyContext context)
        {
            if (Multiplayer.IsClient) return;
            StationComponent station = context.Station;
            if (station == null)
                return;
            double ratio = GetStarTripEnergyCostRatio(station.planetId / 100 - 1);
            if (ratio < 1.0)
                context.EnergyMultiplier *= ratio;
        }

        private static double GetStarTripEnergyCostRatio(int starIndex)
        {
            if (starIndex < 0 || tripEnergyCostRatioByStarIndex == null || starIndex >= tripEnergyCostRatioByStarIndex.Length)
                return 1.0;
            return tripEnergyCostRatioByStarIndex[starIndex];
        }

        private static bool IsStarCovered(int starIndex)
        {
            return GetStarTripEnergyCostRatio(starIndex) < 1.0;
        }

        private static bool IsPositionInWarpField(VectorLF3 position)
        {
            List<WarpArrayData> list = arrays;
            if (list == null)
                return false;
            for (int i = 0; i < list.Count; i++)
            {
                WarpArrayData data = list[i];
                Vector3 disVector = position - data.uPos;
                if (disVector.x * disVector.x + disVector.y * disVector.y + disVector.z * disVector.z <= data.squaredRadius)
                    return true;
            }
            return false;
        }

        internal static void Remove(int starIndex)
        {
            if (starIndex < 0 || arrays == null)
                return;
            bool changed = false;
            lock (arrays)
            {
                for (int i = arrays.Count - 1; i >= 0; i--)
                {
                    if (arrays[i].starIndex == starIndex)
                    {
                        arrays.RemoveAt(i);
                        changed = true;
                    }
                }
            }
            if (!changed)
                return;
            ApplyArraysChanged();
        }

        public static double GetRadiusByEnergyPerFrame(long energyPerFrame)
        {
            double radiusLightYear = Math.Pow(1.0 * energyPerFrame, radiusEnergyPowIndex) / radiusEnergyDivisor;
            if (radiusLightYear > 300)
                radiusLightYear = 300;
            return radiusLightYear * 60 * 40000;
        }

        public static double GetTripEnergyCostRatioByEnergyPerFrame(long energyPerFrame)
        {
            return 1.0 * tripCostEnergyDivisor / (tripCostEnergyDivisor + energyPerFrame);
        }

        public static void IntoOtherSave()
        {
            InitBeforeLoad();
            CheckSectorWarpArrays();
            Logistics.Refresh();
        }
    }
}
