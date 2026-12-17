using UnityEngine;

namespace MoreMegaStructure
{
    public static class Utils
    {
        private static readonly System.Random RandSeed = new System.Random();
        public static string _textColorVanillaBlue = "<color=\"#61D8FFc0\">{1}</color>";
        public static string TextColorVanillaOrange = "<color=\"#FD965ECC\">{1}</color>";
        // 1ly = 60AU = 60 * 40000 m
        public static VectorLF3 RandPosDelta()
        {
            return new VectorLF3(RandSeed.NextDouble() - 0.5, RandSeed.NextDouble() - 0.5, RandSeed.NextDouble() - 0.5);
        }

        public static VectorLF3 RandVerticalPosDelta(VectorLF3 normal)
        {
            //if (normal.x == 0 && normal.y == 0)
            //    return new VectorLF3(RandSeed.NextDouble() - 0.5, RandSeed.NextDouble() - 0.5, 0);
            //else if (normal.y == 0 && normal.z == 0)
            //    return new VectorLF3(0, RandSeed.NextDouble() - 0.5, RandSeed.NextDouble() - 0.5);
            //else if (normal.x == 0 && normal.z == 0)
            //    return new VectorLF3(RandSeed.NextDouble() - 0.5, 0, RandSeed.NextDouble() - 0.5);

            try
            {
                return VectorLF3.Cross(normal, RandPosDelta()).normalized * (RandSeed.NextDouble() - 0.5);
            }
            catch (System.Exception)
            {
                return VectorLF3.zero;
            }
        }

        public static int RandInt(int min, int max)
        {
            return RandSeed.Next(min, max);
        }

        public static float RandF()
        {
            return (float)RandSeed.NextDouble();
        }

        public static void Check(int num = 0, string str = "Check ")
        {
            Debug.Log(str + num.ToString());
        }

        public static void Log(string text)
        {
            Debug.Log(text);
        }

        public static string MegaNameByType(int type)
        {
            switch (type)
            {
                case 1:
                    return "物质解压器".Translate();

                case 2:
                    return "科学枢纽".Translate();

                case 3:
                    return "折跃场广播阵列".Translate();

                case 4:
                    return "星际组装厂".Translate();

                case 5:
                    return "晶体重构器".Translate();

                case 6:
                    return "恒星炮".Translate();

                default:
                    return "戴森球jinx".Translate();
            }
        }

        public static int Limit(int ori, int min, int max)
        {
            if (ori < min)
                return min;
            else if (ori > max)
                return max;
            else return ori;
        }
        //public static bool RebindButtonOnClick(this GameObject go, UnityEngine.Events.UnityAction call)
        //{
        //    if (go == null)
        //        return false;
        //    Button button = go.GetComponent<Button>();
        //    if (button == null)
        //        return false;
        //    GameObject.DestroyImmediate(button);

        //    Button button2 = go.AddComponent<Button>();
        //    button2.onClick.AddListener(call);
        //    go.GetComponent<UIButton>().button = button2;
        //    return true;
        //}

        public static Vector3 GetVertical(Vector3 ori)
        {
            if (ori.x == 0)
                return new Vector3(1, 0, 0);
            else
                return new Vector3(-ori.z / ori.x, 0, 1).normalized;
        }
        public static int UIActualHeight
        {
            get
            {
                return DSPGame.globalOption.uiLayoutHeight > 0 ? DSPGame.globalOption.uiLayoutHeight : UICanvasScalerHandler.GetSuggestUILayoutHeight(DSPGame.globalOption.resolution.height);
            }
        }
    }

}
