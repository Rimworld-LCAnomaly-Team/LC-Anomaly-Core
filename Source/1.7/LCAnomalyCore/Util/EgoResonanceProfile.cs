using LCAnomalyCore.Damage;

namespace LCAnomalyCore.Util
{
    /// <summary>描述单名殖民者当前激活的 E.G.O 套装共鸣快照。</summary>
    public readonly struct EgoResonanceProfile
    {
        public string SetKey { get; }
        public int Tier { get; }
        public LCRiskLevel RiskLevel { get; }
        public bool HasWeapon { get; }
        public bool HasSuit { get; }
        public bool HasGift { get; }
        public float OutgoingDamageMultiplier { get; }
        public float IncomingDamageFactor { get; }
        public float MoveSpeedOffset { get; }
        public float WorkSpeedOffset { get; }
        public string SignatureKey { get; }

        public bool IsActive => Tier >= 2 && !string.IsNullOrEmpty(SetKey);

        public EgoResonanceProfile(
            string setKey,
            int tier,
            LCRiskLevel riskLevel,
            bool hasWeapon,
            bool hasSuit,
            bool hasGift,
            float outgoingDamageMultiplier,
            float incomingDamageFactor,
            float moveSpeedOffset,
            float workSpeedOffset,
            string signatureKey)
        {
            SetKey = setKey;
            Tier = tier;
            RiskLevel = riskLevel;
            HasWeapon = hasWeapon;
            HasSuit = hasSuit;
            HasGift = hasGift;
            OutgoingDamageMultiplier = outgoingDamageMultiplier;
            IncomingDamageFactor = incomingDamageFactor;
            MoveSpeedOffset = moveSpeedOffset;
            WorkSpeedOffset = workSpeedOffset;
            SignatureKey = signatureKey;
        }
    }
}
