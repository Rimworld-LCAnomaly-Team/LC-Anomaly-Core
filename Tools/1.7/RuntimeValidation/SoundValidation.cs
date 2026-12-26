using HarmonyLib;
using System.Reflection;
using Verse;
using Verse.Sound;

namespace LC17Validation;

// Record requests before distance, volume and voice limiting. No changes to the game's sound decisions.
internal sealed class SoundValidation : IDisposable
{
    private readonly Harmony harmony = new("LC17Validation.SoundProbe");
    private static readonly MethodInfo Play = AccessTools.Method(typeof(SoundStarter), "PlayOneShot",
        new[] { typeof(SoundDef), typeof(SoundInfo) });
    private static SoundValidation active;
    private readonly List<(string key, int frame)> calls = new();
    private readonly int start = GenTicks.TicksGame;
    private readonly int offset;

    internal SoundValidation(int initialFrame = 0)
    {
        if (active != null) throw new InvalidOperationException("Nested sound probes");
        offset = initialFrame;
        harmony.Patch(Play, prefix: new HarmonyMethod(typeof(SoundValidation), nameof(Record)));
        active = this;
    }

    private static void Record(SoundDef __0)
    {
        if (active != null && __0?.defName is { } key)
            active.calls.Add((key, GenTicks.TicksGame - active.start + active.offset));
    }

    public void Dispose()
    {
        active = null;
        harmony.Unpatch(Play, HarmonyPatchType.Prefix, harmony.Id);
    }

    internal void Clear() => calls.Clear();

    internal void Count(SoundDef sound, int expected)
    {
        if (sound == null) return;
        int found = calls.Count(x => x.key == sound.defName);
        if (found != expected)
            throw new InvalidOperationException($"[LC17 Sound] {sound.defName} expected {expected}, got {found}: " +
                string.Join(", ", calls.Select(x => x.key)));
    }

    internal void Unit(string cue, int count = 1) =>
        Count(DefDatabase<SoundDef>.GetNamed("LC_Archive_" + cue), count);

    internal static Sustainer Held(Traverse state, string field, string expected)
    {
        var source = state.Field(field).GetValue();
        var voice = Traverse.Create(source).Field("current").GetValue<Sustainer>();
        if (voice?.def?.defName != expected || voice is { Ended: true })
            throw new InvalidOperationException($"[LC17 Sound] expected {expected ?? "silence"}, got {voice?.def?.defName}");
        return voice;
    }

    internal void CheckGrind(ThingComp comp)
    {
        var data = Traverse.Create(comp);
        Clear();
        AccessTools.Method(comp.GetType(), "Grind").Invoke(comp, new object[] { null });
        Unit("SingingMachine_Hit");
        Unit("SingingMachine_Special", 0);
        Unit("SingingMachine_Death", 0);
        foreach (int age in new[] { 119, 120, 121, 344, 345, 346 })
        {
            data.Field("started").SetValue(GenTicks.TicksGame - age);
            data.Method("TickContained").GetValue();
            Unit("SingingMachine_Hit");
            Unit("SingingMachine_Special", age < 120 ? 0 : 1);
            Unit("SingingMachine_Death", age < 345 ? 0 : 1);
        }
        data.Field("clip").SetValue(null);
        foreach (string field in new[] { "started", "until", "next", "songAt" })
            data.Field(field).SetValue(0);
    }

    private string[] ClassicTrace() => calls.Where(x =>
            (x.key.StartsWith("LC_", StringComparison.Ordinal) && !x.key.StartsWith("LC_Archive_", StringComparison.Ordinal))
            || x.key.StartsWith("BurrowingHeaven_", StringComparison.Ordinal))
        .Select(x => x.key + "@" + x.frame).OrderBy(t => t, StringComparer.Ordinal).ToArray();

    internal void Openings()
    {
        string[] trace = ClassicTrace();
        Log.Message($"[LC17 Sound] {trace.Length} original cues up to checkpoint");
        foreach (string cue in new[] { "LC_WellCheers_EgoShot@0", "LC_VoidDream_EgoShot@0", "LC_Ego_Spear@0",
                                      "LC_Ego_Mace@0", "LC_GrinderMk4_Hit@12" })
            if (trace.Count(t => t == cue) != 1)
                throw new InvalidOperationException("[LC17 Sound] missing or repeated " + cue);
        CheckUnrelated();
    }

    private void CheckUnrelated()
    {
        foreach (string key in new[] { "LC_Cosmos_Sing", "LC_BigBird_Dead1", "LC_WellCheers_Drink", "LC_VoidDream_Shout",
                    "BurrowingHeaven_scream", "LC_SolemnLament_BloomWhite", "LC_SolemnLament_BloomBlack",
                    "LC_Gaze_SawLoop", "LC_DerFreischutz_Shoot" })
            Count(DefDatabase<SoundDef>.GetNamed(key), 0);
    }

    internal string[] Techniques()
    {
        var trace = calls.Where(x => x.key.StartsWith("LC_Archive_", StringComparison.Ordinal))
            .Select(x => x.key.Substring(11) + "@" + x.frame).OrderBy(t => t, StringComparer.Ordinal).ToArray();
        if (trace.Length != 56 || trace.Select(t => t.Split('_')[0]).Distinct().Count() != 41)
            throw new InvalidOperationException("[LC17 Sound] missing, new or duplicate skill cues: " + string.Join(", ", trace));
        foreach (string cue in new[] {
            "KingOfGreed_Dash@17", "Censored_Art@24", "BigBadWolf_Weapon@22", "TrainingRabbit_Weapon@30",
            "KnightOfDespair_Art@28", "KnightOfDespair_Weapon@40", "KnightOfDespair_Art@52",
            "SilentOrchestra_First@22", "SilentOrchestra_Second@34", "SilentOrchestra_Third@46",
            "QueenBee_Weapon@16", "QueenBee_Weapon@22", "QueenBee_Weapon@28", "RedShoes_Weapon@19", "RedShoes_Weapon@32" })
            if (trace.Count(t => t == cue) != 1)
                throw new InvalidOperationException("[LC17 Sound] expected " + cue + " among " + string.Join(", ", trace));
        if (trace.Any(x => x.Contains("_Special@") && !x.StartsWith("WhiteNight_")))
            throw new InvalidOperationException("[LC17 Sound] creature special used by an employee");
        CheckUnrelated();
        var classic = ClassicTrace();
        // At least one distinct post-save impact for each of the original 20 runners.
        foreach (string cue in new[] {
            "LC_AllAroundHelper_Spark@36", "LC_Lamp_Hammer@26", "BurrowingHeaven_attack@20",
            "LC_DerFreischutz_Bullet@28", "LC_DerFreischutz_PierceHit@28", "LC_FairyFestival_Special@24",
            "LC_Cosmos_Hit@20", "LC_Funeral_Attack@38", "LC_Justitia_Slash2@22", "LC_Ego_Rifle@16",
            "LC_LittleRed_Atk2@54", "LC_Sound_BulletHeal@20", "LC_Ppodae_Fist@28", "LC_PunishingBird_MawBite@32",
            "LC_Scarecrow_Drink@32", "LC_Schadenfreude_SkillEnd@48", "LC_ScorchedGirl_Explode@24",
            "LC_SnowQueen_EnergyFreeze@18", "LC_VoidDream_Skill@26", "LC_Woodsman_AxeHit@24",
            "LC_WellCheers_Dispense@18" })
            if (classic.Count(t => t == cue) != 1)
                throw new InvalidOperationException("[LC17 Sound] expected " + cue + " once among " + string.Join(", ", classic));
        Log.Message($"[LC17 Sound] {trace.Length} + {classic.Length} technique cues after checkpoint");
        return trace.Concat(classic).ToArray();
    }
}
