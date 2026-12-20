using System.Diagnostics;
using LCAnomalyCore.Buildings;
using Verse;

namespace LC17Validation;

// Let RimWorld drive both simulation and frames after saving the full facility. This run does
// not modify the checkpoint used by the deterministic load/breach pass.
internal sealed class LiveStressSample
{
    private readonly int target;
    private readonly bool afterBreach;
    private readonly int start = Find.TickManager.TicksGame;
    private readonly Stopwatch timer = Stopwatch.StartNew();
    private readonly List<double> intervals = new();
    private double previous;
    private int slowed;
    private int forcedNormal;

    internal LiveStressSample(Map map, int ticks, bool loading)
    {
        afterBreach = loading;
        target = ticks;
        var rooms = map.listerBuildings.AllBuildingsColonistOfClass<Building_AbnormalityContainmentTerminal>();
        CameraJumper.TryJump(rooms.FirstOrDefault(t => t.IsStudySessionActive) ?? rooms.First());
        Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
    }

    internal bool Done()
    {
        double now = timer.Elapsed.TotalSeconds;
        intervals.Add((now - previous) * 1000d);
        previous = now;
        if (Find.TickManager.CurTimeSpeed != TimeSpeed.Superfast) slowed++;
        if (Find.TickManager.TickRateMultiplier <= 1f) forcedNormal++;
        if (Find.TickManager.Paused) Find.TickManager.CurTimeSpeed = TimeSpeed.Superfast;
        int ticks = Find.TickManager.TicksGame - start;
        if (ticks < target && now < Math.Max(90d, target / 50d)) return false;
        Find.TickManager.CurTimeSpeed = TimeSpeed.Paused;
        intervals.Sort();
        Log.Message(FormattableString.Invariant($"[LC17 Stress] phase=live requested=Superfast ticks={ticks} seconds={now:F2} tps={ticks/now:F1} updatesPerSec={intervals.Count/now:F1} updateP95ms={intervals[(int)(intervals.Count*0.95)]:F2} otherSpeedUpdates={slowed}/{intervals.Count} effectiveNormalOrSlower={forcedNormal}"));
        if (ticks < target) Log.Error("[LC17 Validation] Map test failed: real-time sample stalled.");
        else Log.Message(afterBreach ? "[LC17 Validation] SAVE LOAD PASS; Stress" : "[LC17 Validation] MAP PASS; Stress");
        return true;
    }
}
