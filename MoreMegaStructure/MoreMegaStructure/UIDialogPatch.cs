using UnityEngine;

namespace MoreMegaStructure
{
    public class UIDialogPatch
    {
        public static void ShowUIDialog(string title, string conclusion, int type = 0, Sprite sprite = null, ItemProto[] items = null)
        {
            if (type == 1)
                DSPCore.UiResearchResultDialog.ShowSprite(title, sprite, conclusion);
            else
                DSPCore.UiResearchResultDialog.Show(type == 0 ? title : string.Empty, conclusion, items, "游戏提示gm".Translate());
        }
    }
}
