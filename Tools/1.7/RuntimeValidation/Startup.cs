using System.Reflection;
using System.Text;
using RimWorld;
using RimWorld.Planet;
using Verse;

namespace LC17Validation;

[StaticConstructorOnStartup]
public static class Startup
{
    public static bool Enabled => Environment.GetEnvironmentVariable("LC17_RUNTIME_TEST") == "1";
    public static bool IsSeries(Def def) => def.modContentPack != null &&
        (def.modContentPack.PackageId.ToLowerInvariant().StartsWith("darthcy.lc.") ||
         def.modContentPack.PackageId == "lcanomaly.animationstudio");

    static Startup()
    {
        if (!Enabled) return;
        LongEventHandler.ExecuteWhenFinished(() =>
        {
            try
            {
                string profile = Environment.GetEnvironmentVariable("LC17_DLC_PROFILE");
                if (profile != null && ModsConfig.AnomalyActive != (profile == "All"))
                    throw new InvalidOperationException("Unexpected Anomaly state for profile " + profile);
                Log.Message("[LC17 Validation] Profile=" + profile + "; AnomalyActive=" + ModsConfig.AnomalyActive);
                var report = new StringBuilder();
                foreach (string method in new[] { "AppendGeneralLoadErrors", "AppendDefInjectionsLoadErros" })
                    typeof(LanguageReportGenerator).GetMethod(method, BindingFlags.NonPublic | BindingFlags.Static)
                        ?.Invoke(null, new object[] { report });
                File.WriteAllText(Path.Combine(GenFilePaths.SaveDataFolderPath, "translation-errors.txt"), report.ToString());
                foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading.Where(IsSeries))
                {
                    if (typeof(LCAnomalyCore.Misc.LC_FX_Standard).IsAssignableFrom(def.thingClass)
                        && def.drawerType != DrawerType.None && def.graphicData == null
                        && def.thingClass.GetMethod("DrawAt", BindingFlags.Instance | BindingFlags.NonPublic)?.DeclaringType == typeof(Thing))
                        throw new InvalidOperationException($"Missing graphic or custom renderer on active transition {def.defName}");
                    foreach (string error in def.ConfigErrors())
                        Log.Error("[LC17 Validation] Config " + def.defName + ": " + error);
                    if (def.race != null && !def.race.Humanlike && !def.race.IsMechanoid && def.race.trainability == null)
                        Log.Error("[LC17 Validation] Missing trainability on " + def.defName);
                }
                Log.Message("[LC17 Validation] Def validation complete.");
                if (Environment.GetEnvironmentVariable("LC17_TEST_MODE") == "startup") return;
                if (Environment.GetEnvironmentVariable("LC17_TEST_MODE") == "load")
                {
                    GameDataSaveLoader.LoadGame("LC17_Validation");
                    return;
                }
                LongEventHandler.QueueLongEvent(() =>
                {
                    Current.ProgramState = ProgramState.Entry;
                    Game.ClearCaches();
                    Current.Game = new Game { InitData = new GameInitData(), Scenario = ScenarioDefOf.Crashlanded.scenario };
                    Find.Scenario.PreConfigure();
                    Current.Game.storyteller = new Storyteller(StorytellerDefOf.Cassandra, DifficultyDefOf.Rough);
                    // A fixed small world avoids unrelated NPC-leader generation failures in the 1.7 beta.
                    var factions = DefDatabase<FactionDef>.AllDefsListForReading
                        .Where(f => f.requiredCountAtGameStart > 0 && (f.isPlayer || f.hidden)).ToList();
                    // 1.7 requires both orbital factions. Creating their leaders during
                    // FactionManager.PostLoadInit can query partially deserialized relatives.
                    if (ModsConfig.OdysseyActive)
                    {
                        foreach (var orbital in new[] { FactionDefOf.TradersGuild, FactionDefOf.Salvagers })
                            if (!factions.Contains(orbital)) factions.Add(orbital);
                    }
                    Current.Game.World = WorldGenerator.GenerateWorld(0.05f, "LC-Standalone-1.7", OverallRainfall.Normal,
                        OverallTemperature.Normal, OverallPopulation.Normal, LandmarkDensity.Normal, factions);
                    Find.GameInitData.ChooseRandomStartingTile();
                    Find.GameInitData.mapSize = 150;
                    if (ModsConfig.IdeologyActive) Find.Scenario.PostIdeoChosen();
                    Find.GameInitData.PrepForMapGen();
                    Find.Scenario.PreMapGenerate();
                }, "Play", "GeneratingMap", true, null);
            }
            catch (Exception e) { Log.Error("[LC17 Validation] Startup failed: " + e); }
        });
    }
}
