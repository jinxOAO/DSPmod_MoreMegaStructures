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
        internal static Text SpConsumePowText;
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

        public void Awake()
        {
            IASpdFactor = Config.Bind("config", "InterstellarAssemblySpeedFactor", 0.2,
                                              "Higher will make the interstellar assembly work faster with the same energy. 在同样的能量水平下，此项越高，星际组装厂的工作速度越快。可以是小数。");
            NonlinearEnergy = Config.Bind("config", "NonlinearEnergyAssignmentAdjust2", true,
                                                "Turn this to true will let you adjust the energy allocation of the Interstellar Assembly more finely within the range of lower value. 将此项设置为true能够使你在调整星际组装厂配方的能量分配时，在较低分配比例的区间内更加精细地调整。");
            NoWasteResources = Config.Bind("config", "NoWasteResources", true,
                                                 "Turn this to false might slightly increase the game speed. But this will cause: if one of the various materials required by a recipe in Interstellar Assembly is insufficient, (its supply cannot meet the speed of full-speed production). Although the actual output will slow down, other sufficient materials may still be consumed at full speed, which means that they may be wasted.  将此项设置为false可能会轻微提升游戏速度，但这会导致：当星际组装厂中的部分原材料不支持满速消耗时，虽然产出速度按照最低供应原材料的速度为准，但其他充足供应的原材料仍被满速消耗而产生浪费。");
            ReverseStarCannonShellAlignDirection = Config.Bind("config", "ReverseStarCannonShellAlignDirection", false, "Turn this to true will reverse the align direction of all the shell of star cannon when firing, which means the south pole (of the shells) will point to the target star rather than the north pole.  将此项设置为true会反转恒星炮开火时壳层的对齐方向，这意味着所有壳层的南极将指向目标恒星开火（而非默认的北极）。如果你的炮口造反了，可以尝试更改此项设置。");
            ShowIAUIWhenOpenDE = Config.Bind("config", "AutoShowDEUI", true, "Set this to true will force to show the Interstellar Assembly's UI when opening/switching its Megastructure Editor Panel. Set to false will maintain the IA UI's last state. 将此项设置为true将在每次打开星际组装厂的巨构编辑器面板时，强制显示UI。设置为false则会维持上次的状态。");
            StarCannonOnly = Config.Bind("config", "StarCannonOnly", false, "Set this to true will disable all mega structures except DysonSphere and StarCannon. 将此项设置为true将禁用除了戴森球和恒星炮以外的任何巨构。");
            EnableLandingProtection = Config.Bind("config", "EnableLandingProtection", true, "If you've installed the CustomCreateBirthStar or GalacticScale, enabling this option will prevent possible issues with logistics ships being unable to land, but it may cause non-warp speeds of logistics ships to be very fast in the early stages of the game. 若安装遗产mod或GalacticScale，开启此项将防止可能产生的物流船无法降落的问题，但会导致物流船非曲速的速度在游戏初期就很快。");
            var mod = DspCore.Bind(this);
            mod.MountAssetBundle("mmstabicon", MMSProtos.Assets, "assets/megastructuretab/");
            const string tabIcon = GUID + ".tabIcon";
            Icons.FromResources(tabIcon, GUID, MMSProtos.Icon("megaStructureTabIcon"));
            var tab = mod.AddTab("MegaStructures:MegaStructuresTab", "巨构建筑", "Megastructures", tabIcon);
            MMSProtos.Register(mod, tab);
            mod.DataFinalFixes(_ => MmsProfiler.Register());
            Lifecycle.OnBeforeLoad(_ => loading = true);
            Lifecycle.OnAfterLoad(() => loading = false);
            Lifecycle.OnNewGame(() => loading = false);
            RegisterStructures(mod);
            WarpArray.Register(mod);
            MmsSync.Register(mod, Info.Metadata.Version.ToString());
            mod.PublishService(new BattleService(), BattleService.ServiceId);
            Saves.Register(GUID, Export, Import, IntoOtherSave, legacyDspModSaveImport: new DspModSaveImport(ImportLegacy)
            {
                MaxBlockBytes = 64L * 1024 * 1024,
                BeforeGameImport = reader =>
                {
                    int version = reader.ReadInt32();
                    if (version > 0 && version < SaveVersion) Saves.ActivateLegacyProtoIds(GUID, "moddsv");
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
            if (Multiplayer.IsClient) MmsSync.TryApplyJoin();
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

        private static void ResetSession()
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
