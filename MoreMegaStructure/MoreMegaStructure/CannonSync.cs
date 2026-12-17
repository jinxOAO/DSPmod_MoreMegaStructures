using System.Collections.Generic;
using System.IO;
using UnityEngine;
using static MoreMegaStructure.StarCannon;

namespace MoreMegaStructure
{
    internal static class CannonSync
    {
        private const string Command = MmsSync.Prefix + "fire";
        private const string State = MmsSync.Prefix + "cannon";
        private static readonly List<(int Id, VectorLF3 Position)> endpoints = new List<(int, VectorLF3)>();
        private static int lastStar = -1, lastTarget, lastHive, lastLevel, lastTargets;
        private static long lastSent;
        private static EStarCannonState lastState;

        internal static void Register(DSPCore.ModContext mod)
        {
            MmsSync.Packet(mod, State, Read);
            MmsSync.Packet(mod, MmsSync.Prefix + "fireDenied", r => UIRealtimeTip.Popup((r.ReadBoolean() ? "无法优先射击该巢穴警告" : "目标无法定位警告").Translate()));
            MmsSync.Relay(mod, Command, 29, (r, player) =>
            {
                int source = r.ReadInt32(), target = r.ReadInt32(), hive = r.ReadInt32();
                bool priority = r.ReadBoolean();
                if (source < 0 || source != ResolveCannonStarIndex() || (uint)target >= GameMain.galaxy.starCount) return;
                if (!(priority ? Prioritize(target, hive) : TryFire(target, hive)))
                    MmsSync.Send(MmsSync.Prefix + "fireDenied", w => w.Write(priority), player);
            });
        }

        internal static bool Request(int star, int hive, bool priority) => MmsSync.Request(Command, w =>
        {
            w.Write(starCannonStarIndex); w.Write(star); w.Write(hive); w.Write(priority);
        });

        internal static void Reset()
        {
            endpoints.Clear();
            lastStar = -1;
            lastSent = 0;
            StarCannonLaserRenderer.Clear();
        }

        internal static void SetEndpoint(int index, int id, VectorLF3 position)
        {
            while (endpoints.Count <= index) endpoints.Add(default);
            endpoints[index] = (id, position);
        }

        internal static void Tick(long tick)
        {
            if (starCannonStarIndex < 0) { lastStar = -1; return; }
            int targets = 0;
            foreach (int id in currentTargetIds) targets = unchecked(targets * 31 + id);
            bool changed = lastStar != starCannonStarIndex || lastState != state || lastHive != priorTargetHiveOriAstroId
                || lastTarget != currentTargetStarIndex || lastLevel != starCannonLevel;
            int interval = (int)state > 0 ? 10 : state == EStarCannonState.Standby ? 120 : 30;
            if (!changed && tick - lastSent < (lastTargets == targets ? interval : 3)) return;
            if (!MmsSync.Send(State, Write)) return;
            lastSent = tick;
            lastStar = starCannonStarIndex;
            lastState = state;
            lastTarget = currentTargetStarIndex;
            lastHive = priorTargetHiveOriAstroId;
            lastLevel = starCannonLevel;
            lastTargets = targets;
        }

        internal static void Write(BinaryWriter w)
        {
            w.Write(starCannonStarIndex);
            if (starCannonStarIndex < 0) return;
            w.Write((int)state);
            w.Write(starCannonLevel);
            w.Write(time);
            w.Write(endAimTime);
            w.Write(warmTimeNeed);
            w.Write(cooldownTimeNeed);
            w.Write(chargingTimeNeed);
            w.Write(maxFireDuration);
            w.Write(damagePerTick);
            w.Write(damageReductionPerLy);
            w.Write(maxRange);
            w.Write(maxAimCount);
            w.Write(currentTargetStarIndex);
            w.Write(priorTargetHiveOriAstroId);
            w.Write(reverseDirection);
            var layers = GameMain.data.dysonSpheres[starCannonStarIndex]?.layersIdBased;
            w.Write(layers?.Length ?? 0);
            if (layers != null)
            {
                foreach (var layer in layers)
                {
                    w.Write(layer != null);
                    if (layer == null) continue;
                    var rotation = layer.orbitRotation;
                    w.Write(rotation.x); w.Write(rotation.y); w.Write(rotation.z); w.Write(rotation.w);
                    w.Write(layer.currentAngle);
                }
            }
            w.Write(currentTargetIds.Count);
            for (int i = 0; i < currentTargetIds.Count; i++)
            {
                int id = currentTargetIds[i];
                w.Write(id);
                bool found = state == EStarCannonState.Fire && i < endpoints.Count && endpoints[i].Id == id;
                w.Write(found);
                if (!found) continue;
                // 使用相对目标恒星的坐标，避免远端星系精度损失，也无需客户端具备敌人池。
                var offset = endpoints[i].Position - GameMain.galaxy.stars[currentTargetStarIndex].uPosition;
                w.Write((float)offset.x); w.Write((float)offset.y); w.Write((float)offset.z);
            }
        }

        internal static void Read(BinaryReader r)
        {
            int source = r.ReadInt32();
            if (source < 0) { Reset(); ResetClientState(); return; }
            if (source >= GameMain.data.dysonSpheres.Length) throw new InvalidDataException("Invalid cannon star");
            if (currentTargetIds == null || spaceSector != GameMain.data.spaceSector) InitBeforeLoad();
            var previous = state;
            starCannonStarIndex = source;
            state = (EStarCannonState)r.ReadInt32();
            starCannonLevel = r.ReadInt32();
            time = r.ReadInt32();
            endAimTime = r.ReadInt32();
            warmTimeNeed = r.ReadInt32();
            cooldownTimeNeed = r.ReadInt32();
            chargingTimeNeed = r.ReadInt32();
            maxFireDuration = r.ReadInt32();
            damagePerTick = r.ReadInt32();
            damageReductionPerLy = r.ReadInt32();
            maxRange = r.ReadDouble();
            maxAimCount = r.ReadInt32();
            currentTargetStarIndex = r.ReadInt32();
            priorTargetHiveOriAstroId = r.ReadInt32();
            reverseDirection = r.ReadInt32();
            // 只应用主机姿态。调用轨道编辑入口可能触发联机模组的编辑广播。
            var layers = GameMain.data.dysonSpheres[source]?.layersIdBased;
            int layerCount = r.ReadInt32();
            for (int i = 0; i < layerCount; i++)
            {
                if (!r.ReadBoolean()) continue;
                var rotation = new Quaternion(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                float angle = r.ReadSingle();
                if (layers == null || i >= layers.Length || layers[i] == null || state == EStarCannonState.Standby) continue;
                layers[i].orbitRotation = rotation;
                layers[i].currentAngle = angle;
            }
            endpoints.Clear();
            currentTargetIds.Clear();
            int count = r.ReadInt32();
            for (int i = 0; i < count; i++)
            {
                int id = r.ReadInt32();
                currentTargetIds.Add(id);
                if (r.ReadBoolean()) SetEndpoint(i, id, GameMain.galaxy.stars[currentTargetStarIndex].uPosition
                    + new VectorLF3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()));
            }
            if (previous != state && (int)state <= 0) StarCannonLaserRenderer.Clear();
        }

        // 只更新画面。阶段、计时、命中点和伤害始终由主机计算。
        internal static void Render(long tick)
        {
            if ((uint)starCannonStarIndex >= GameMain.data.dysonSpheres.Length || (int)state <= 0) return;
            var sphere = GameMain.data.dysonSpheres[starCannonStarIndex];
            if (sphere?.layersIdBased == null || MoreMegaStructure.GetMegaType(starCannonStarIndex) != 6
                || (uint)currentTargetStarIndex >= GameMain.galaxy.starCount) return;
            var target = GameMain.galaxy.stars[currentTargetStarIndex].uPosition;
            if (state == EStarCannonState.Align) return;
            int intensity = Mathf.Clamp((time - endAimTime) * maxSideLaserIntensity / Mathf.Max(1, warmTimeNeed), 0, maxSideLaserIntensity);
            if (sphere.layersIdBased.Length > 1) LaserEffect3(sphere, tick, intensity, target);
            if (state != EStarCannonState.Fire) return;
            DrawMain(sphere, target);
            for (int i = 0; i < endpoints.Count; i++)
                if (endpoints[i].Id != 0) DrawImpact(i, target, endpoints[i].Position, currentTargetStarIndex);
        }
    }
}
