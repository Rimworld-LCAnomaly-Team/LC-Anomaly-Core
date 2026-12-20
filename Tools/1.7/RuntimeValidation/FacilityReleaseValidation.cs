using System.Reflection;
using LCAnomalyCore.GameComponent;
using LCAnomalyCore.Settings;
using LCAnomalyCore.UI;
using RimWorld;
using Verse;

namespace LC17Validation;

internal static class FacilityReleaseValidation
{
    private const BindingFlags Private = BindingFlags.NonPublic;
    private static readonly FieldInfo GuideRead = typeof(GameComponent_LC).GetField("BreachGuideRead", Private | BindingFlags.Instance);

    public static void Run(Map map, bool loading)
    {
        var state = GameComponent_LC.Instance;
        if (loading)
        {
            if (!Equals(GuideRead.GetValue(state), true)) throw new InvalidOperationException("Breach guide acknowledgement lost.");
            for (int i = 0; i < 120; ++i) Find.TickManager.DoSingleTick();
            return;
        }

        var settings = Setting_LCAnomalyCore_Main.Settings;
        bool master = settings.If_EnableLCWarning, music = settings.If_EnableLCWarningMusic, visual = settings.If_EnableLCWarningOverlay;
        int oldPoints = state.CurWarningPoints;
        try
        {
            settings.If_EnableLCWarning = true;
            settings.If_EnableLCWarningMusic = false;
            settings.If_EnableLCWarningOverlay = true;
            state.CurWarningPoints = 0;
            for (int i = 0; i < 1801; i++) state.WarningOverlay.Tick();
            state.CurWarningPoints = 101;
            if (state.CurWarningPoints != 100 || !state.WarningOverlay.IsActive)
                throw new InvalidOperationException("Silent escalation/upper clamp failed.");
            settings.If_EnableLCWarningOverlay = false;
            if (state.WarningOverlay.IsActive) throw new InvalidOperationException("Visual warning option ignored.");
            state.CurWarningPoints = 4;
            state.CurWarningPoints -= 3;
            state.CurWarningPoints -= 3;
            if (state.CurWarningPoints != 0) throw new InvalidOperationException("Warning residual.");
        }
        finally
        {
            state.CurWarningPoints = oldPoints;
            settings.If_EnableLCWarning = master;
            settings.If_EnableLCWarningMusic = music;
            settings.If_EnableLCWarningOverlay = visual;
        }
        Pawn worker = PawnGenerator.GeneratePawn(new PawnGenerationRequest(PawnKindDefOf.Colonist, Faction.OfPlayer,
            forceGenerateNewPawn: true, fixedBiologicalAge: 25, canGeneratePawnRelations: false));
        GenSpawn.Spawn(worker, CellFinder.RandomClosewalkCellNear(map.Center, map, 8), map);
        worker.apparel.DestroyAll();
        var armor = (Apparel)ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamed("Apparel_MeatLanternSuit"));
        armor.TryGetComp<CompQuality>()?.SetQuality(QualityCategory.Normal, ArtGenerationContext.Colony);
        worker.apparel.Wear(armor);
        object[] args = { worker, null, 0f, 0f, 0f, 0f };
        typeof(MainTabWindow_LCFacility).GetMethod("GetBestFourColorResistances", Private | BindingFlags.Static).Invoke(null, args);
        if (!args.Skip(2).Cast<float>().SequenceEqual(new[] { 0.8f, 0.7f, 1.2f, 2f }))
            throw new InvalidOperationException("Suit weaknesses missing: " + string.Join("/", args.Skip(2)));
        GuideRead.SetValue(state, true);
        Log.Message("[LC17 Validation] FACILITY PASS; silent alert, overlay toggle, clamp, employee gear, guide");
    }
}
