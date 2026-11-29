using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared._Orbitra.Surgery;

/// <summary>Настраивает последствия отдельных ударов и накопление огнестрельного урона после защиты.</summary>
[Prototype]
public sealed partial class OrbitraTraumaPrototype : IPrototype
{
    [IdDataField] public string ID { get; private set; } = default!;

    [DataField(required: true)] public OrbitraTraumaRoll Fracture = new();
    [DataField(required: true)] public OrbitraTraumaRoll InternalBleeding = new();
    [DataField(required: true)] public OrbitraTraumaRoll Shrapnel = new();
    [DataField(required: true)] public OrbitraTraumaRoll Dismemberment = new();
    [DataField(required: true)] public HashSet<EntProtoId> FragmentProjectiles = new();

    [DataField] public OrbitraTraumaRoll OrganInjury = new();
    [DataField] public OrbitraTraumaRoll OrganFailure = new();
    /// <summary>Верхняя граница случайного порога для следующей огнестрельной травмы органа.</summary>
    [DataField] public FixedPoint2 MaxBallisticOrganThreshold;
    [DataField] public float TorsoOrganWeight = 80f;
    [DataField] public float HeadOrganWeight = 20f;
    [DataField] public float ExplosionEarChance;
    [DataField] public TimeSpan FlashEyeDuration = TimeSpan.FromSeconds(4);
    [DataField] public float FlashEyeChance;

    [DataField] public float FracturedLegSpeed = 0.72f;
    [DataField] public float SplintedLegSpeed = 0.91f;
    [DataField] public float FracturedArmDelay = 1.6f;
    [DataField] public float SplintedArmDelay = 1.15f;
    [DataField] public float TickSeconds = 3f;
    [DataField] public float DismemberBloodLoss = 12f;
    [DataField] public float DismemberBleedRate = 2.5f;
    [DataField] public FixedPoint2 BloodLoss = 3f;
    [DataField] public FixedPoint2 IncisionBloodLoss = 1f;
    [DataField] public FixedPoint2 BandagedBloodLoss = 1f;
    /// <summary>Доля обычного кровотечения от попадания, оставившего осколок в тканях.</summary>
    [DataField] public float FragmentBleedMultiplier = 1f;
    [DataField] public DamageSpecifier FragmentDamage = new();
    [DataField] public float DressingSeconds = 120f;
    [DataField] public float SplintSeconds = 300f;
}

[DataDefinition]
public sealed partial class OrbitraTraumaRoll
{
    [DataField(required: true)] public FixedPoint2 Threshold;
    [DataField(required: true)] public float Chance;
}
