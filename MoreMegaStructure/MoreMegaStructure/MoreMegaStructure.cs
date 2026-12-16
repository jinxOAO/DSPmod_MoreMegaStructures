using System.Collections.Generic;
using System.IO;
using BepInEx;
using BepInEx.Configuration;
using DSPCore;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

namespace MoreMegaStructure
{
    [BepInDependency(DSPCorePlugin.PluginGuid)]
    [BepInPlugin(GUID, "MoreMegaStructure", "2.0.4")]
    public partial class MoreMegaStructure : BaseUnityPlugin
    {
        public const string GUID = "Gnimaerd.DSP.plugin.MoreMegaStructure";
        internal const int SaveVersion = 205;
        internal static int savedModVersion;
        internal const int LegacyStars = 1000;
        internal const int LegacyStarsV190 = 1200;
        internal const long multifunctionComponentHeat = 4500000000L;
        internal static bool isRemoteReceiveingGear;
        internal static int maxAutoReceiveGear = 1000;
        internal static Sprite iconInterCompo;
        public static ConfigEntry<double> IASpdFactor;
        public static ConfigEntry<bool> NonlinearEnergy;
        public static ConfigEntry<bool> NoWasteResources;
        public static ConfigEntry<bool> ReverseStarCannonShellAlignDirection;
        public static ConfigEntry<bool> ShowIAUIWhenOpenDE;
        public static ConfigEntry<bool> StarCannonOnly;
        public static ConfigEntry<bool> EnableLandingProtection;
        public static GameObject selectAutoReceiveGearLimitObj;
        public static GameObject selectAutoReceiveGearLimitLabelObj;
        public static GameObject selectAutoReceiveGearLimitComboBoxObj;
        public static UIComboBox selectAutoReceiveGearLimitComboBox;
        public static StarData curStar;           //编辑巨构建筑页面当前显示的恒星的数据
        public static DysonSphere curDysonSphere; //戴森球编辑界面正在浏览的戴森球

        public static int GetMegaType(int starIndex) => MegaStructures.GetAssigned(starIndex).LegacyTypeId ?? 0;

        private void RegisterOptions(ModContext mod)
        {
            var section = mod.OptionsSection("config", "MoreMegaStructure").ForSettingsPage();
            IASpdFactor = Config.Bind<double>(section.SectionName, "InterstellarAssemblySpeedFactor", 0.2,
                "Higher values increase output at the same power. 同等功率下，倍率越高，产量越大。");
            NonlinearEnergy = Config.Bind<bool>(section.SectionName, "NonlinearEnergyAssignmentAdjust2", true,
                "Adjust small energy shares more precisely. 更精细地调整星际组装厂配方的低能量分配比例。");
            NoWasteResources = Config.Bind<bool>(section.SectionName, "NoWasteResources", true,
                "Limit consumption to actual output when an ingredient runs short. 缺料时按实际产量消耗其他原料。");
            ReverseStarCannonShellAlignDirection = Config.Bind<bool>(section.SectionName, "ReverseStarCannonShellAlignDirection", false,
                "Aim the south pole of each shell at the target on the next shot. 下次瞄准时用壳层南极对准目标。");
            ShowIAUIWhenOpenDE = Config.Bind<bool>(section.SectionName, "AutoShowDEUI", true,
                "Show the assembly panel when opening or switching stars. 打开编辑器或切换到星际组装厂时自动显示面板，关闭后保留上次状态。");
            StarCannonOnly = Config.Bind<bool>(section.SectionName, "StarCannonOnly", false,
                "Allow only Dyson spheres and star cannons. Restart to refresh recipes. 仅允许建造戴森球和恒星炮，重启游戏后刷新配方列表。");
            EnableLandingProtection = Config.Bind<bool>(section.SectionName, "EnableLandingProtection", true,
                "Raise minimum sail speed for CustomCreateBirthStar or GalacticScale. 使用遗产或 GalacticScale 时提高物流船最低航速，避免无法降落。");

            section.BindExisting(IASpdFactor, new OptionUi(DisplayName: "星际组装厂速度倍率\nInterstellar Assembly speed") { CanReset = true, Order = -1 });
            section.BindExisting(NonlinearEnergy, new OptionUi(DisplayName: "精细调节低能量配比\nFine control at low power") { CanReset = true });
            section.BindExisting(NoWasteResources, new OptionUi(DisplayName: "缺料时节约原料\nPrevent material waste") { CanReset = true });
            section.BindExisting(ReverseStarCannonShellAlignDirection, new OptionUi(DisplayName: "反转恒星炮壳层朝向\nReverse star cannon alignment") { CanReset = true });
            section.BindExisting(ShowIAUIWhenOpenDE, new OptionUi(DisplayName: "自动显示星际组装厂面板\nAuto-show assembly panel") { CanReset = true });
            section.BindExisting(StarCannonOnly, new OptionUi(DisplayName: "仅允许戴森球和恒星炮\nDyson spheres and cannons only") { CanReset = true });
            section.BindExisting(EnableLandingProtection, new OptionUi(DisplayName: "物流船降落保护\nLogistics vessel landing assist") { CanReset = true });

            IASpdFactor.SettingChanged += (_, _) => StarAssembly.ApplySpeedFactor();
            EnableLandingProtection.SettingChanged += (_, _) => MmsSync.LandingProtectionChanged();
        }

        public void Awake()
        {
            var mod = DspCore.Bind(this);
            RegisterOptions(mod);
            mod.MountAssetBundle("mmstabicon", MMSProtos.Assets, "assets/megastructuretab/");
            const string tabIcon = GUID + ".tabIcon";
            Icons.FromResources(tabIcon, mod.Guid, MMSProtos.Icon("megaStructureTabIcon"));
            var tab = mod.AddTab("MegaStructures:MegaStructuresTab", "巨构建筑", "Megastructures", tabIcon);
            MMSProtos.Register(mod, tab);
            mod.DataFinalFixes(_ => MmsProfiler.Register(mod));
            Lifecycle.OnBeforeLoad(_ => loading = true);
            Lifecycle.OnAfterLoad(() => loading = false);
            Lifecycle.OnNewGame(() => loading = false);
            RegisterStructures(mod);
            WarpArray.Register(mod);
            MmsSync.Register(mod, Info.Metadata.Version.ToString());
            mod.PublishService(new BattleService(), BattleService.ServiceId);
            mod.Save(Export, Import, IntoOtherSave, CoreLoadOrder.Postload, new DspModSaveImport(ImportLegacy)
            {
                MaxBlockBytes = 64L * 1024 * 1024,
                BeforeGameImport = reader =>
                {
                    int version = reader.ReadInt32();
                    if (version > 0 && version < SaveVersion) Saves.ActivateLegacyProtoIds(mod.Guid, "moddsv");
                }
            });

            Harmony.CreateAndPatchAll(typeof(MoreMegaStructure));
            Harmony.CreateAndPatchAll(typeof(UIStarCannon));
            Harmony.CreateAndPatchAll(typeof(UIMechaWindowPatcher));
            Harmony.CreateAndPatchAll(typeof(UIDialogPatch));
            Harmony.CreateAndPatchAll(typeof(UIStationWindowPatcher));
            Harmony.CreateAndPatchAll(typeof(UIWarpArray));
        }

        public void Start()
        {
            VirtualIcons.TryGet(MMSProtos.Assets + "integratedcomponents", out iconInterCompo);
            LateInitOtherUI();
            StarAssembly.InitUI();
            UIStarCannon.InitAll();
            UIStationWindowPatcher.InitAll();
        }

        public void Update()
        {
            if (Multiplayer.IsMultiplayerActive) AssemblyTransfer.Update();
            if (curStar != null && GameMain.isRunning && lastEditorTick != GameMain.gameTick)
            {
                lastEditorTick = GameMain.gameTick;
                StarAssembly.UIFrameUpdate(lastEditorTick);
                if (lastEditorTick / 60 != lastRefreshSecond)
                {
                    lastRefreshSecond = lastEditorTick / 60;
                    MegaStructures.RefreshEditor();
                }
            }
            if (Input.GetKeyDown(KeyCode.R) && UIRoot.instance.uiGame.starmap.active && !VFInput.inputing)
            {
                StarCannon.OnFireButtonClick();
            }
        }

        public static void LateInitOtherUI()
        {
            if (selectAutoReceiveGearLimitObj != null) return;
            selectAutoReceiveGearLimitObj
                = Instantiate(
                    GameObject.Find(
                        "UI Root/Overlay Canvas/In Game/Windows/Mecha Window/information/movement-panel"));
            selectAutoReceiveGearLimitObj.name = "gear-max-num";
            selectAutoReceiveGearLimitObj.transform.SetParent(GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Mecha Window/information").transform);
            selectAutoReceiveGearLimitObj.transform.localScale = new Vector3(1, 1, 1);
            selectAutoReceiveGearLimitObj.transform.localPosition = new Vector3(-240, -390, 0);
            selectAutoReceiveGearLimitObj.SetActive(true);
            GameObject.Destroy(selectAutoReceiveGearLimitObj.transform.Find("title").gameObject);
            GameObject.Destroy(selectAutoReceiveGearLimitObj.transform.Find("value-1").gameObject);
            GameObject.Destroy(selectAutoReceiveGearLimitObj.transform.Find("label-2").gameObject);

            selectAutoReceiveGearLimitLabelObj
                = Instantiate(
                    GameObject.Find(
                        "UI Root/Overlay Canvas/In Game/Windows/Statistics Window/performance-bg/cpu-panel/Scroll View/Viewport/Content/label"),
                    selectAutoReceiveGearLimitObj.transform);
            Text oriNarrowText = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Mecha Window/information/construction-panel/label-1")
                                           .GetComponent<Text>();
            Text oriAlphaText = GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Mecha Window/information/construction-panel/title")
                                           .GetComponent<Text>();

            selectAutoReceiveGearLimitObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 63);
            DestroyImmediate(selectAutoReceiveGearLimitObj.GetComponent<UnityEngine.EventSystems.EventTrigger>()); // 这个是为了阻止：因为鼠标悬停此Object，导致原本的（作为instantiate的源）Object里面的问号标志被触发显示。

            selectAutoReceiveGearLimitLabelObj.name = "title";
            selectAutoReceiveGearLimitLabelObj.SetActive(true);
            selectAutoReceiveGearLimitLabelObj.transform.localPosition = new Vector3(10, -6, 0);
            selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().font = oriNarrowText.font;
            selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().fontSize = 13;
            selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().text = "远程折跃多功能组件限制".Translate();
            selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().material = oriAlphaText.material;
            selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().color = oriAlphaText.color;

            selectAutoReceiveGearLimitComboBoxObj
                = Instantiate(GameObject.Find("UI Root/Overlay Canvas/In Game/Windows/Statistics Window/dyson-bg/top/TimeComboBox"),
                                         selectAutoReceiveGearLimitObj.transform);
            selectAutoReceiveGearLimitComboBoxObj.name = "combo-box";
            selectAutoReceiveGearLimitComboBoxObj.SetActive(true);
            selectAutoReceiveGearLimitComboBoxObj.transform.localPosition = new Vector3(130, -30, 0);
            selectAutoReceiveGearLimitComboBoxObj.transform.localScale = new Vector3(0.8f, 0.8f, 0.8f);

            selectAutoReceiveGearLimitComboBox = selectAutoReceiveGearLimitComboBoxObj.GetComponent<UIComboBox>();
            selectAutoReceiveGearLimitComboBox.onItemIndexChange.RemoveAllListeners();
            selectAutoReceiveGearLimitComboBox.Items = new List<string> { "远程接收关闭gm".Translate(), "1000", "2000", "组件无限制".Translate() };
            selectAutoReceiveGearLimitComboBox.itemIndex = 1;
            selectAutoReceiveGearLimitComboBox.text = selectAutoReceiveGearLimitComboBox.Items[selectAutoReceiveGearLimitComboBox.itemIndex];
            selectAutoReceiveGearLimitComboBox.onItemIndexChange.AddListener(OnGearLimitChange);
            selectAutoReceiveGearLimitComboBox.enabled = true;
        }

        public static void RefreshUIWhenLoad()
        {
            if (selectAutoReceiveGearLimitComboBox != null && selectAutoReceiveGearLimitLabelObj != null)
            {
                selectAutoReceiveGearLimitLabelObj.GetComponent<Text>().text = "远程折跃多功能组件限制".Translate();
                selectAutoReceiveGearLimitComboBox.Items = new List<string> { "远程接收关闭gm".Translate(), "1000", "2000", "组件无限制".Translate() };
                selectAutoReceiveGearLimitComboBox.text = selectAutoReceiveGearLimitComboBox.Items[selectAutoReceiveGearLimitComboBox.itemIndex];
            }
        }

        public static void OnGearLimitChange()
        {
            int index = selectAutoReceiveGearLimitComboBox.itemIndex;
            maxAutoReceiveGear = index * 1000;
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(UIDysonEditor), "_OnLateUpdate")]
        public static void TickStarAssemblyTodoList()
        {
            UIStarAssemblyTodoList.LateUpdate();
            // 不要在这里调 __instance._LateUpdate()：它就转发到本方法，postfix 里再调会无限递归
        }

        internal static void ClearClientWorld()
        {
            ClearSessionFields();
            StarAssembly.ResetAndInitArchiveData();
            StarAssembly.ApplySpeedFactor();
            UIStarAssemblyTodoList.InitData();
            StarCannon.ResetClientState();
            MmsStats.Clear();
        }

        private static void ResetSession()
        {
            MmsSync.ResetWorld();
            ClearSessionFields();
        }

        private static void ClearSessionFields()
        {
            curStar = null;
            curDysonSphere = null;
            lastEditorTick = lastRefreshSecond = -1;
            hashGenByAllSN = 0;
            isRemoteReceiveingGear = false;
            maxAutoReceiveGear = 1000;
            StarCannonLaserRenderer.Clear();
            StarCannon.SetBattleFactors(1, 1);
            StarCannon.cooldownTimeNeed = 600;
        }

        private static void RefreshSession()
        {
            if (selectAutoReceiveGearLimitComboBox != null)
                selectAutoReceiveGearLimitComboBox.itemIndex = maxAutoReceiveGear / 1000;
            RefreshUIWhenLoad();
            StarCannon.starCannonStarIndex = StarCannon.ResolveCannonStarIndex();
            WarpArray.IntoOtherSave();
            UIWarpArray.IntoOtherSave();
        }

        private static void Export(BinaryWriter writer)
        {
            writer.Write(SaveVersion);
            writer.Write(maxAutoReceiveGear);
            StarAssembly.Export(writer);
            StarCannon.Export(writer);
        }

        private static void Import(BinaryReader reader)
        {
            if (Multiplayer.IsClient) { IntoOtherSave(); return; }
            ResetSession();
            savedModVersion = reader.ReadInt32();
            if (savedModVersion != SaveVersion) throw new InvalidDataException($"MMS save version {savedModVersion}");
            maxAutoReceiveGear = reader.ReadInt32();
            StarAssembly.Import(reader);
            StarAssembly.CalcInGameData();
            StarCannon.Import(reader);
            RefreshSession();
        }

        private static void ImportLegacy(BinaryReader reader)
        {
            if (Multiplayer.IsClient) { IntoOtherSave(); return; }
            ResetSession();
            savedModVersion = reader.ReadInt32();
            if (savedModVersion <= 0 || savedModVersion >= SaveVersion)
                throw new InvalidDataException($"MMS legacy save version {savedModVersion}");
            var types = new int[savedModVersion >= 190 ? LegacyStarsV190 : LegacyStars];
            for (int i = 0; i < types.Length; i++) types[i] = reader.ReadInt32();
            MegaStructures.ImportLegacyTypes(types);
            if (savedModVersion >= 101)
            {
                maxAutoReceiveGear = reader.ReadInt32();
                reader.ReadInt64(); // 早期远程接收进度
            }
            if (savedModVersion >= 110)
            {
                StarAssembly.Import(reader, types);
                StarAssembly.CalcInGameData();
            }
            else StarAssembly.IntoOtherSave();
            if (savedModVersion >= 130) StarCannon.Import(reader);
            else StarCannon.IntoOtherSave();
            if (savedModVersion >= 200)
            {
                // 可选统计历史位于块尾。个别旧档统计损坏时保留前面已成功读入的玩法数据。
                try { MmsStats.ImportLegacy(reader); }
                catch (System.Exception ex) { Diagnostics.Warn(GUID, "legacy.statistics", ex.Message); }
            }
            RefreshSession();
        }

        private static void IntoOtherSave()
        {
            ResetSession();
            savedModVersion = SaveVersion;
            StarAssembly.IntoOtherSave();
            StarCannon.IntoOtherSave();
            RefreshSession();
        }

        private static string Capacity2Str(double capacityPerSecond)
        {
            if (capacityPerSecond >= 100 || capacityPerSecond == 0)
                return Capacity2Str((long)capacityPerSecond);
            if (capacityPerSecond >= 10)
            {
                return capacityPerSecond.ToString("F1") + " ";
            }

            if (capacityPerSecond >= 1)
            {
                return capacityPerSecond.ToString("F2") + " ";
            }

            return capacityPerSecond.ToString("F3") + " ";
        }

        internal static string Capacity2Str(long capacityPerSecond)
        {
            long midValue;
            string unitStr = "";
            if (capacityPerSecond >= 1000000000000000000)
            {
                midValue = capacityPerSecond / 1000000000000000;
                //return (midValue / 1000.0).ToString("G3") + " E";
                unitStr = " E";
            }
            else if (capacityPerSecond >= 1000000000000000)
            {
                midValue = capacityPerSecond / 1000000000000;
                //return (midValue / 1000.0).ToString("G3") + " P";
                unitStr = " P";
            }
            else if (capacityPerSecond >= 1000000000000)
            {
                midValue = capacityPerSecond / 1000000000;
                //return (midValue / 1000.0).ToString("G3") + " T";
                unitStr = " T";
            }
            else if (capacityPerSecond >= 1000000000)
            {
                midValue = capacityPerSecond / 1000000;
                //return (midValue / 1000.0).ToString("G3") + " G";
                unitStr = " G";
            }
            else if (capacityPerSecond >= 1000000)
            {
                midValue = capacityPerSecond / 1000;
                //return (midValue / 1000.0).ToString("G3") + " M";
                unitStr = " M";
            }
            else if (capacityPerSecond >= 1000)
            {
                midValue = capacityPerSecond;
                //return (midValue / 1000.0).ToString("G3") + " k";
                unitStr = " k";
            }
            else
            {
                return (capacityPerSecond + " ");
            }

            if (midValue >= 100000)
            {
                return (midValue / 1000) + unitStr;
            }

            if (midValue >= 10000)
            {
                return ((midValue / 100) / 10.0) + unitStr;
            }

            return ((midValue / 10) / 100.0) + unitStr;
        }
    }

    public enum EMegaType
    {
        DysonSphere = 0,
        MatterDecompressor = 1,
        ScienceNexus = 2,
        WarpArray = 3,
        InterstellarAssembly = 4,
        CrystalReconstructor = 5,
        StarCannon = 6
    }
}
