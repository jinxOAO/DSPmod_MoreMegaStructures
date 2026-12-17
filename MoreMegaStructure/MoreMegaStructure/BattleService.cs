using DSPCore;
using System;

namespace MoreMegaStructure
{
    /// <summary>深空来敌通过 DSPCore.Interop 获取此服务。恒星下标从 0 开始，时间单位为游戏帧。</summary>
    public sealed class BattleService
    {
        private const string Prefix = MoreMegaStructure.GUID + ":";
        public const string ServiceId = Prefix + "battle.v1";
        public const string DropletKey = Prefix + "droplet";
        public const string SimKey = Prefix + "sim";
        public const string IntegratedComponentKey = Prefix + "integrated_component";
        internal BattleService() { }

        public int GetMegaType(int starIndex) => MoreMegaStructure.GetMegaType(starIndex);
        public string GetStructureKey(int starIndex) => MegaStructures.GetAssignedKey(starIndex);
        public int CannonStarIndex => StarCannon.ResolveCannonStarIndex();
        public EStarCannonState CannonState => StarCannon.state;
        public int CannonLevel => StarCannon.starCannonLevel;
        public int CannonTime => StarCannon.time;
        public int CannonTargetStarIndex => StarCannon.currentTargetStarIndex;
        public int CannonDamagePerTick => StarCannon.damagePerTick;
        public int CannonChargeTicks => StarCannon.chargingTimeNeed;
        public bool TryFire(int targetStarIndex, int hiveAstroId = -1) => StarCannon.TryFire(targetStarIndex, hiveAstroId);
        public void SetCooldownTicks(int ticks) => StarCannon.SetCooldownTimeNeed(ticks);
        /// <summary>正数缩短当前冷却或充能阶段，负数延长，调整范围限于当前阶段。</summary>
        public void AdjustCooldown(int deltaTicks) => StarCannon.AdjustCooldown(deltaTicks);

        public void SetCannonModifiers(float chargeSpeed, float damage)
        {
            if (!(chargeSpeed > 0) || float.IsInfinity(chargeSpeed)) throw new ArgumentOutOfRangeException(nameof(chargeSpeed));
            if (!(damage > 0) || float.IsInfinity(damage)) throw new ArgumentOutOfRangeException(nameof(damage));
            StarCannon.SetBattleFactors(chargeSpeed, damage);
        }

        public void SetAssemblyRelics(bool blueBuff, bool r002, bool r106, bool r208)
        {
            StarAssembly.blueBuffByTCFV = blueBuff ? 1 : 0;
            StarAssembly.r002ByTCFV = r002 ? 1 : 0;
            StarAssembly.r106ByTCFV = r106 ? 1 : 0;
            StarAssembly.r208ByTCFV = r208 ? 1 : 0;
        }

        public bool TryGetItemId(string key, out int id)
        {
            id = 0;
            return !string.IsNullOrWhiteSpace(key) && Protos.TryResolveItemId(key.StartsWith(Prefix, StringComparison.Ordinal) ? key : Prefix + key, out id);
        }

        private static Func<EMegaType, StarData, MegaStructureValidationResult> validate;
        internal static int? SharedTechId { get; private set; }

        /// <summary>在 Data 阶段登记共享配方的实际科技编号和额外规划条件。</summary>
        public void ConfigureTechnology(int sharedTechId, Func<EMegaType, StarData, MegaStructureValidationResult> canAssign)
        {
            if (sharedTechId <= 0) throw new ArgumentOutOfRangeException(nameof(sharedTechId));
            SharedTechId = sharedTechId;
            validate = canAssign;
        }

        internal static MegaStructureValidationResult Validate(EMegaType type, StarData star) =>
            validate?.Invoke(type, star) ?? new MegaStructureValidationResult(true);
    }
}
