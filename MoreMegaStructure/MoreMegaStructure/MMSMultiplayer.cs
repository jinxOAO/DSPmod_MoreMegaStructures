using System;
using System.Reflection;
using BepInEx;
using crecheng.DSPModSave;
using HarmonyLib;
using NebulaAPI;
using NebulaAPI.Interfaces;
using NebulaAPI.Networking;
using NebulaAPI.Packets;
using UnityEngine;

namespace MoreMegaStructure
{
    /// <summary>
    /// 联机热路径门面。
    /// 【隔离铁律】本类绝不引用任何 Nebula 类型（NebulaModAPI / IMultiplayerSession 等），
    /// 只持有普通字段与委托钩子，由 <see cref="MMSMultiplayer"/> 在 Nebula 存在时反向赋值。
    /// 这样在「未安装 Nebula 的单机」里，主文件的 patch 调用 <see cref="ShouldRunSim"/> 只会加载本类，
    /// 不会触发 NebulaAPI 程序集解析，从根上避免 FileLoadException 导致的红字/崩溃。
    /// </summary>
    public static class MMSNet
    {
        /// <summary>当前是否处于 Nebula 联机会话中（主机或客户端皆 true）。</summary>
        public static volatile bool SessionActive;

        /// <summary>本地是否为客户端（主机/专用服务器/单机均为 false）。</summary>
        public static volatile bool IsClient;

        /// <summary>是否有离散变更待主机立即广播（由 <see cref="MMSMultiplayer"/> 的 Update 消费并清零；客户端不会消费，故安全）。</summary>
        public static volatile bool PendingDirty;

        /// <summary>主机权威运行门控：客户端不重复执行任何改仿真状态的逻辑，其余（主机/专用/单机）照常运行。</summary>
        public static bool ShouldRunSim => !(SessionActive && IsClient);

        /// <summary>离散用户操作（改巨构类型、编辑 IA 配方、恒星炮瞄准等）后调用，缩短同步延迟。可高频安全调用，主机端会去抖为每帧至多一次。</summary>
        public static void MarkDirty() => PendingDirty = true;
    }

    /// <summary>
    /// 原生 Nebula 多人集成入口。全程序集中【唯一】引用 Nebula 类型的插件类。
    /// 采用硬依赖：<c>[BepInDependency(NebulaModAPI.API_GUID)]</c> —— 未装 Nebula 时 BepInEx 直接跳过本插件，
    /// 同程序集的 <see cref="MoreMegaStructure"/> 主插件不受影响，单机行为零变化。
    /// </summary>
    [BepInPlugin("Gnimaerd.DSP.plugin.MoreMegaStructure.MP", "MoreMegaStructure Multiplayer", "2.0.4")]
    [BepInDependency(NebulaModAPI.API_GUID)]
    [BepInDependency("Gnimaerd.DSP.plugin.MoreMegaStructure")]
    public class MMSMultiplayer : BaseUnityPlugin, IMultiplayerMod
    {
        private static IModCanSave Save;

        // 周期快照节流
        private static float lastSentTime;
        private static float syncInterval = 3f;

        /// <summary>供包处理器回调以应用主机状态到客户端（在处理器静态类与实例间桥接）。</summary>
        internal static MMSMultiplayer Instance;

        // ---- IMultiplayerMod：加入房间时由 Nebula 调用，做版本一致性门禁 ----
        public string Version => MoreMegaStructure.modVersion.ToString();

        public bool CheckVersion(string hostVersion, string clientVersion)
        {
            // 巨构存档 blob 结构随 modVersion 变化，必须完全一致，否则高低版本互通会 Import 越界/错位崩溃。
            return hostVersion == clientVersion;
        }

        private void Awake()
        {
            Instance = this;
            try
            {
                syncInterval = Mathf.Max(1f, this.Config.Bind("Multiplayer", "StateSyncIntervalSeconds", 3f,
                    "主机向客户端全量同步 MMS 存档状态的最小间隔（秒）。").Value);

                // 取主插件实例上的存档接口（Export 无副作用，Import 见下方注意事项）。
                if (MoreMegaStructure.Instance == null)
                {
                    Logger.LogError("[MMS-MP] 未找到 MoreMegaStructure 主插件实例，存档同步不可用。");
                    return;
                }
                Save = MoreMegaStructure.Instance;

                // 注册本程序集内的包处理器
                NebulaModAPI.RegisterPackets(Assembly.GetExecutingAssembly());

                // 会话生命周期事件
                NebulaModAPI.OnMultiplayerGameStarted += OnGameStarted;
                NebulaModAPI.OnMultiplayerGameEnded += OnGameEnded;

                var harmony = new Harmony("Gnimaerd.DSP.plugin.MoreMegaStructure.MP");
                harmony.PatchAll(typeof(MMSMultiplayer));

                Logger.LogInfo("[MMS-MP] 原生多人集成已加载。");
            }
            catch (Exception e)
            {
                Logger.LogError("[MMS-MP] 初始化失败：" + e);
            }
        }

        private void OnDestroy()
        {
            NebulaModAPI.OnMultiplayerGameStarted -= OnGameStarted;
            NebulaModAPI.OnMultiplayerGameEnded -= OnGameEnded;
            MMSNet.PendingDirty = false;
            MMSNet.SessionActive = false;
            MMSNet.IsClient = false;
            Instance = null;
        }

        private void OnGameStarted()
        {
            MMSNet.SessionActive = true;
            MMSNet.IsClient = NebulaModAPI.MultiplayerSession?.IsClient ?? false;
            MMSNet.PendingDirty = false;
            lastSentTime = 0f;
        }

        private void OnGameEnded()
        {
            MMSNet.SessionActive = false;
            MMSNet.IsClient = false;
        }

        /// <summary>
        /// 客户端登录：GameMain.Begin 后向主机请求全量 MMS 存档状态。
        /// 同时刷新门面子段，确保即使漏掉 Started 事件也能正确判定角色。
        /// </summary>
        [HarmonyPostfix]
        [HarmonyPatch(typeof(GameMain), "Begin")]
        public static void OnGameBegin()
        {
            bool active = NebulaModAPI.IsMultiplayerActive;
            MMSNet.SessionActive = active;
            var session = NebulaModAPI.MultiplayerSession;
            MMSNet.IsClient = active && (session?.IsClient ?? false);

            if (active && session?.LocalPlayer != null && session.LocalPlayer.IsClient)
            {
                try
                {
                    session.Network.SendPacket<MMSStateRequestPacket>(new MMSStateRequestPacket(MoreMegaStructure.GUID));
                }
                catch (Exception e)
                {
                    Instance?.Logger.LogError("[MMS-MP] 发送状态请求失败：" + e);
                }
            }
        }

        /// <summary>主机周期快照 + 脏标记去抖：覆盖 progress/productStorage/恒星炮 state 等每帧演化的 A 类状态。</summary>
        private void Update()
        {
            if (!MMSNet.SessionActive || MMSNet.IsClient)
            {
                MMSNet.PendingDirty = false;
                return; // 仅主机/专用发送
            }
            // 离散动作(PendingDirty) 或 到达周期阈值 时广播一次；同帧多次 MarkDirty 自然去抖。
            if (!MMSNet.PendingDirty && Time.realtimeSinceStartup - lastSentTime < syncInterval) return;
            MMSNet.PendingDirty = false;
            lastSentTime = Time.realtimeSinceStartup;
            SendData();
        }

        // ---- 发送/接收 ----

        /// <summary>主机向所有客户端广播当前全量存档 blob。</summary>
        public static void SendData()
        {
            var session = NebulaModAPI.MultiplayerSession;
            if (!NebulaModAPI.IsMultiplayerActive || session == null || !session.IsServer) return;
            byte[] bytes = Export();
            if (bytes == null) return;
            try
            {
                session.Network.SendPacket<MMSStatePacket>(new MMSStatePacket(MoreMegaStructure.GUID, bytes));
            }
            catch (Exception e)
            {
                Instance?.Logger.LogError("[MMS-MP] 广播状态失败：" + e);
            }
        }

        /// <summary>主机收到某客户端请求后，只回给该连接。</summary>
        internal static void SendToConnection(INebulaConnection conn)
        {
            byte[] bytes = Export();
            if (bytes == null) return;
            try
            {
                conn.SendPacket<MMSStatePacket>(new MMSStatePacket(MoreMegaStructure.GUID, bytes));
            }
            catch (Exception e)
            {
                Instance?.Logger.LogError("[MMS-MP] 回送状态失败：" + e);
            }
        }

        private static byte[] Export()
        {
            if (Save == null) return null;
            var writer = NebulaModAPI.GetBinaryWriter();
            if (writer == null) return null;
            try
            {
                Save.Export(writer.BinaryWriter);
                return writer.CloseAndGetBytes();
            }
            catch (Exception e)
            {
                Instance?.Logger.LogError("[MMS-MP] Export 失败：" + e);
                return null;
            }
            finally
            {
                writer.Dispose();
            }
        }

        /// <summary>
        /// 客户端应用主机状态。注意：复用 IModCanSave.Import 会连带执行 RefreshUIWhenLoad 等 UI 副作用，
        /// 与 NebulaCompatibilityAssist 的既有做法一致；后续如需更轻量可拆出网络专用 Import。
        /// </summary>
        internal static void ApplyState(byte[] bytes)
        {
            if (Save == null || bytes == null || bytes.Length == 0) return;
            var reader = NebulaModAPI.GetBinaryReader(bytes);
            if (reader == null) return;
            try
            {
                Save.Import(reader.BinaryReader);
            }
            catch (Exception e)
            {
                Instance?.Logger.LogError("[MMS-MP] Import 失败：" + e);
            }
            finally
            {
                reader.Dispose();
            }
        }

        // ---- 数据包与处理器（结构照搬已被验证的 Assist 形态）----

        /// <summary>主机 -> 客户端：全量 MMS 存档状态。</summary>
        public class MMSStatePacket
        {
            public string Guid { get; set; }
            public byte[] Bytes { get; set; }

            public MMSStatePacket() { }

            public MMSStatePacket(string guid, byte[] bytes)
            {
                Guid = guid;
                Bytes = bytes;
            }
        }

        [RegisterPacketProcessor]
        internal class MMSStatePacketProcessor : BasePacketProcessor<MMSStatePacket>
        {
            public override void ProcessPacket(MMSStatePacket packet, INebulaConnection conn)
            {
                if (packet.Guid != MoreMegaStructure.GUID) return;
                // 处理器在接收端运行；接收端是客户端时应用主机权威状态。
                if (!base.IsHost)
                {
                    ApplyState(packet.Bytes);
                }
            }
        }

        /// <summary>客户端 -> 主机：请求全量同步。</summary>
        public class MMSStateRequestPacket
        {
            public string Guid { get; set; }

            public MMSStateRequestPacket() { }

            public MMSStateRequestPacket(string guid)
            {
                Guid = guid;
            }
        }

        [RegisterPacketProcessor]
        internal class MMSStateRequestPacketProcessor : BasePacketProcessor<MMSStateRequestPacket>
        {
            public override void ProcessPacket(MMSStateRequestPacket packet, INebulaConnection conn)
            {
                if (packet.Guid != MoreMegaStructure.GUID) return;
                if (base.IsHost)
                {
                    SendToConnection(conn);
                }
            }
        }
    }
}
