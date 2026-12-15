using HarmonyLib;
using NGPT;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace MoreMegaStructure
{
    public class UIWarpArray
    {
        public static GameObject oriCircle = null;
        public static List<GameObject> arrayCircles;
        public static Transform circleParent = null;
        public static UIStarmap UIStarmap = null;
        public static float circleColorR = 0.399f;
        public static float circleColorG = 0.902f;
        public static float circleColorB = 0.555f;
        public static float circleColorA = 0.315f;
        public static Color warpCircleColor = new Color(circleColorR, circleColorG, circleColorB, circleColorA);

        public static bool showWarpFieldCircle = false;

        public static void InitAll()
        {
            if (oriCircle == null)
            {
                GameObject oriOriCircle = GameObject.Find("UI Root/Overlay Canvas/In Game/Starmap UIs/starmap-screen-ui/cursor-view/functions/func-deco-mask/func-deco-1");
                if (oriOriCircle != null)
                {
                    oriCircle = GameObject.Instantiate(oriOriCircle);
                    oriCircle.SetActive(false);
                    Image image = oriCircle.GetComponent<Image>();
                    if (image != null)
                        image.color = warpCircleColor;
                    TweenEulerAngles tween = oriCircle.GetComponent<TweenEulerAngles>();
                    if (tween != null)
                        GameObject.Destroy(tween);
                }
            }
            if (circleParent == null)
            {
                GameObject starmapUIObj = GameObject.Find("UI Root/Overlay Canvas/In Game/Starmap UIs");
                if (starmapUIObj != null)
                {
                    GameObject warpCirclesObj = new GameObject();
                    warpCirclesObj.name = "warp-field-circles";
                    warpCirclesObj.transform.SetParent(starmapUIObj.transform);
                    warpCirclesObj.transform.localScale = Vector3.one;
                    warpCirclesObj.transform.localPosition = Vector3.zero;
                    warpCirclesObj.SetActive(true);
                    circleParent = warpCirclesObj.transform;
                }
            }
            if (arrayCircles == null)
            {
                arrayCircles = new List<GameObject>();
            }
        }

        private static void EnsureCircles(int warpArrayCount)
        {
            if (oriCircle == null || circleParent == null || arrayCircles == null)
                return;
            while (arrayCircles.Count < warpArrayCount)
            {
                GameObject circle = GameObject.Instantiate(oriCircle);
                circle.name = "warp-field-circle";
                circle.transform.localScale = Vector3.one;
                circle.transform.SetParent(circleParent);
                arrayCircles.Add(circle);
            }
            for (int i = 0; i < arrayCircles.Count; i++)
            {
                bool active = showWarpFieldCircle && i < warpArrayCount;
                if (arrayCircles[i].activeSelf != active)
                    arrayCircles[i].SetActive(active);
            }
        }

        private static int WarpArrayCount
        {
            get { return WarpArray.arrays != null ? WarpArray.arrays.Count : 0; }
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIStarmap), "_OnOpen")]
        public static void RefreshAndShowAll(ref UIStarmap __instance)
        {
            UIStarmap = __instance;
            if (arrayCircles == null || oriCircle == null || circleParent == null)
                InitAll();
            EnsureCircles(WarpArrayCount);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIStarmap), "_OnClose")]
        public static void HideAll()
        {
            UIStarmap = null;
            EnsureCircles(0);
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIStarmap), "_OnUpdate")]
        public static void RefreshUI(ref UIStarmap __instance)
        {
            if (oriCircle == null || circleParent == null) InitAll();
            if (oriCircle == null || circleParent == null) return;

            int warpArrayCount = WarpArrayCount;
            if (arrayCircles == null)
                arrayCircles = new List<GameObject>();
            EnsureCircles(warpArrayCount);

            if (!showWarpFieldCircle)
            {
                return;
            }

            Camera camera = __instance.screenCamera;
            for (int i = 0; i < warpArrayCount && i < arrayCircles.Count; i++)
            {
                GameObject circle = arrayCircles[i];
                int starIndex = WarpArray.arrays[i].starIndex;
                if (__instance.starUIs.Length > starIndex)
                {
                    Vector2 screenPos;
                    __instance.WorldPointIntoScreen(__instance.starUIs[starIndex].starObject.vpos, out screenPos);
                    circle.transform.localPosition = screenPos;

                    // 算圈圈大小
                    // 获取一个与摄像机方向垂直的向量，长度为折跃场半径（换算到屏幕的星球距离还要乘0.00025），然后转换为屏幕坐标
                    double radius = WarpArray.arrays[i].radius;
                    Vector3 radiusPos = Utils.GetVertical(camera.transform.forward) * (float)radius * 0.00025f + __instance.starUIs[starIndex].starObject.vpos;
                    Vector2 edgeScreenPos;
                    __instance.WorldPointIntoScreen(radiusPos, out edgeScreenPos);

                    // 该坐标在屏幕上距离中心的距离就是下面，也就是宇宙中这个半径在星图屏幕中的像素长度
                    float radiusInScreen = (edgeScreenPos - screenPos).magnitude;
                    // 设置图片scale（图片半径）
                    float sizeOri = circle.GetComponent<RectTransform>().sizeDelta.x / 2 / 1.0185f;
                    if (sizeOri == 0)
                        sizeOri = 1;
                    float scale = radiusInScreen / sizeOri;
                    circle.transform.localScale = new Vector3(scale, scale, scale);
                    float rotateSpeed = 2 / ((float)radius / 40000 / 60);
                    if (rotateSpeed < 0.1f)
                        rotateSpeed = 0.1f;
                    if (rotateSpeed > 2)
                        rotateSpeed = 2;
                    circle.transform.localRotation = circle.transform.localRotation * Quaternion.AngleAxis(rotateSpeed, new Vector3(0, 0, 1));
                }
            }
        }

        /// <summary>
        /// DSPCore 星图悬停信息：返回当前恒星是否处于折跃场内及减耗比例。
        /// </summary>
        public static string FormatCursorInfo(StarData star)
        {
            if (star == null || WarpArray.starIsInWhichWarpArray == null || WarpArray.tripEnergyCostRatioByStarIndex == null)
                return null;
            int curStarIndex = star.index;
            if (curStarIndex < 0 || curStarIndex >= WarpArray.starIsInWhichWarpArray.Length
                || curStarIndex >= WarpArray.tripEnergyCostRatioByStarIndex.Length)
                return null;
            int listIndex = WarpArray.starIsInWhichWarpArray[curStarIndex];
            if (listIndex >= 0 && WarpArray.arrays != null && listIndex < WarpArray.arrays.Count)
            {
                int warpFieldStarIndex = WarpArray.arrays[listIndex].starIndex;
                double energyConsumptionReduction = 1.0 - WarpArray.tripEnergyCostRatioByStarIndex[curStarIndex];
                return string.Format("折跃场已覆盖信息".Translate(), GameMain.galaxy.stars[warpFieldStarIndex].displayName, energyConsumptionReduction * 100);
            }
            return "折跃场未覆盖信息".Translate();
        }

        /// <summary>
        /// DSPCore 星图开关回调：直接设置折跃场范围显示状态。
        /// </summary>
        public static void SetShowWarpFieldCircle(bool show)
        {
            showWarpFieldCircle = show;
            if (arrayCircles == null)
                return;
            int warpArrayCount = WarpArrayCount;
            for (int i = 0; i < arrayCircles.Count; i++)
            {
                bool active = showWarpFieldCircle && i < warpArrayCount;
                if (arrayCircles[i].activeSelf != active)
                    arrayCircles[i].SetActive(active);
            }
        }

        public static void IntoOtherSave()
        {
            HideAll();
        }
    }
}
