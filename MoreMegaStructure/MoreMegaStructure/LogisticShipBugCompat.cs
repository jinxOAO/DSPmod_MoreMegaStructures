using BepInEx.Bootstrap;
using DSPCore;

namespace MoreMegaStructure
{
    internal static class LogisticShipBugCompat
    {
        private const string CustomBirthStar = "kumor.plugin.CustomCreateBirthStar";
        private const string GalacticScale = "dsp.galactic-scale.2";
        private static bool installed;

        internal static void Register(ModContext mod)
        {
            const string description = "Raise the minimum sail speed so logistics vessels can land in custom star systems.";
            mod.PatchForPlugin("landing-protection-ccbs", CustomBirthStar, () => installed = true, description);
            mod.PatchForPlugin("landing-protection-gs2", GalacticScale, () => installed = true, description);
        }

        // 两个插件都可能在 MMS 之后启动，进入游戏时再核对一次。
        internal static bool Enabled => MoreMegaStructure.EnableLandingProtection.Value &&
            (installed || Chainloader.PluginInfos.ContainsKey(CustomBirthStar) || Chainloader.PluginInfos.ContainsKey(GalacticScale));
    }
}
