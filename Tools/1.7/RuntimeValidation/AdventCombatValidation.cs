using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Comp.Pawns;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using static LC17Validation.AdventValidation;
using Damage = LCAnomalyCore.Defs.DamageDefOf;

namespace LC17Validation;

// Observe incoming strokes before body part selection and armour. Only test
// dummies are protected so that later frames can reuse the same formation.
internal static class AdventCombatValidation
{
    private static readonly List<(Pawn Target,DamageDef Type,float Amount)> hits=new();
    private static readonly HashSet<Pawn> subjects=new();

    private static bool Observe(Pawn __instance,ref DamageInfo dinfo,out bool absorbed)
    {
        absorbed=subjects.Contains(__instance);
        if (absorbed) hits.Add((__instance,dinfo.Def,dinfo.Amount));
        return !absorbed;
    }

    internal static IntVec3 FieldCentre(Map map)
    {
        // Only the east-west lane, the bystander and the staging cells have to be clear.
        var lane=Enumerable.Range(-4,14).Select(n=>IntVec3.East*n)
            .Concat(Enumerable.Range(-2,6).Select(n=>IntVec3.North*n))
            .Append(IntVec3.East*4+IntVec3.North*2).ToArray();
        foreach (var c in GenRadial.RadialCellsAround(map.Center,48,true))
            if (c.InBounds(map) && !c.Fogged(map) && lane.All(offset=>
                {
                    var x=c+offset;
                    return x.InBounds(map) && x.Standable(map) && x.CanBeSeenOverFast(map)
                        && x.GetEdifice(map)==null && x.GetFirstPawn(map)==null;
                })) return c;
        throw new InvalidOperationException("Advent: no clear test strip");
    }

    // Exercise the actual Yin/Yang wave against a chamber and against a living
    // battle formation. Exclude unrelated fixtures from the inversion lane.
    internal static void Inversion(Map map,Pawn boss,Pawn guard=null,Pawn heretic=null)
    {
        var yin=PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamed("Yin"),LCContainmentUtility.AbnormalityFaction);
        var source=yin.GetComp<CompAbnormality>();
        source.MarkRoamingWithoutAlert();
        var cell=GenRadial.RadialCellsAround(boss.Position,6,false)
            .First(c=>c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map)==null);
        GenSpawn.Spawn(yin,cell,map);
        try
        {
            var seen=Field<List<Pawn>>(source,"seen");
            seen.AddRange(map.mapPawns.AllPawnsSpawned.Where(p=>p!=boss && p!=guard && p!=heretic));
            var ai=Traverse.Create(source);
            int now=GenTicks.TicksGame;
            var comp=boss.GetComp<CompAbnormality>();
            int counter=comp.QliphothCountCurrent;
            float hp=LCEntityHealthUtility.GetCurrentHealth(boss);
            if (guard!=null)
            {
                float before=LCEntityHealthUtility.GetCurrentHealth(guard);
                Log.Message($"[LC17] ADVENT INVERSION before Yin={cell} boss={boss.Position} guard={guard.Position} HP={before}");
                Check(Math.Abs(before-1000f)<.08f && guard.health.summaryHealth.SummaryHealthPercent>=.999f &&
                    !Get<bool>(guard.GetComp<CompAbnormality>(),"Kneeling"),
                    $"expected a standing full-health guardian before inversion, got {before} HP, {string.Join(",",guard.health.hediffSet.hediffs)}");
            }
            for (int t=54;t<=208;t++)
            {
                ai.Field("started").SetValue(now-t);
                ai.Field("until").SetValue(now-t+240);
                Call(source,"Invert");
            }
            Check(seen.Contains(boss),"Yin/Yang missed the lane");
            if (guard==null)
            {
                Check(counter==1 && comp.QliphothCountCurrent==2,"contained WhiteNight counter did not invert");
                return;
            }
            Check(Get<bool>(Event(map),"Active") && Weapons(map)==0 &&
                Math.Abs(LCEntityHealthUtility.GetCurrentHealth(boss)-hp)<.01f,"dragon suppressed or wounded WhiteNight");
            Check(seen.Contains(guard) && Get<bool>(guard.GetComp<CompAbnormality>(),"Kneeling") &&
                !guard.Dead && Math.Abs(LCEntityHealthUtility.GetCurrentHealth(guard)-1)<.08f,
                $"dragon vs guardian seen={seen.Contains(guard)} down={Get<bool>(guard.GetComp<CompAbnormality>(),"Kneeling")} dead={guard.Dead} LC={LCEntityHealthUtility.GetCurrentHealth(guard)} vanilla={guard.health.summaryHealth.SummaryHealthPercent}");
            Check(seen.Contains(heretic) && !heretic.Dead && !heretic.InMentalState,"dragon affected the Heretic");
            Log.Message("[LC17] ADVENT INVERSION PASS; counter inverted, WhiteNight and Heretic immune, Guardian kneels.");
        }
        finally { yin.Destroy(); }
    }

    internal static void Run(Map map,Pawn[] group,Pawn boss,Pawn heretic)
    {
        var harmony=new Harmony("LC17Validation.AdventCombat");
        var method=AccessTools.Method(typeof(Pawn),nameof(Pawn.PreApplyDamage));
        var center=FieldCentre(map);
        var a=Staff(map,center);
        var b=Staff(map,center);
        var c=Staff(map,center);
        var old=heretic.Position;
        var oldBoss=boss.Position;
        var scythe=group[2];
        var guard=group[10];
        var wand=group[4];
        var spear=group[7];
        var targets=new[]{a,b,c};
        static CompAbnormality AI(Pawn p)=>p.GetComp<CompAbnormality>();
        static void Tick(Pawn p,int ticks)
        {
            Jump(ticks);
            Call(AI(p),"TickBreached");
        }
        static void Ready(Pawn p,Pawn target)
        {
            var state=Traverse.Create(AI(p));
            state.Field("enemy").SetValue(target);
            state.Field("next").SetValue(0);
            state.Field("until").SetValue(0);
            state.Field("clip").SetValue(null);
            state.Field("hitAt").SetValue(0);
            hits.Clear();
        }
        static void Clip(Pawn p,string name)
        {
            var actual=Field<string>(AI(p),"clip");
            Check(actual==name,$"{p.def} expected {name}, got {actual}");
        }
        static void Place(Pawn p,IntVec3 where)
        {
            p.Position=where;
            p.Notify_Teleported();
        }
        void Pose(Pawn p,string name,int frame,int duration,bool left=false)
        {
            AdventPreview.Render(p,name,p.def.defName+name+(left?"West":""),left,frame,duration);
        }

        try
        {
            subjects.UnionWith(targets);
            subjects.Add(heretic);
            harmony.Patch(method,prefix:new HarmonyMethod(typeof(AdventCombatValidation),nameof(Observe)){priority=Priority.First});
            Place(boss,center+IntVec3.North*3);
            Place(heretic,center+IntVec3.North);
            Place(a,center+IntVec3.East*2);
            Place(b,center+IntVec3.East);
            Place(c,center+IntVec3.West*2);
            foreach (var p in new[]{scythe,guard})
            {
                Place(p,center);
                foreach (var name in new[]{"Up","Downstroke","Reach"})
                {
                    for(int i=0;i<60;i++)
                    {
                        Ready(p,a);
                        Tick(p,1);
                        if (Field<string>(AI(p),"clip")==name) break;
                    }
                    Clip(p,name);
                    if (name=="Reach")
                    {
                        Tick(p,36);
                        Clip(p,"Hold");
                        Check(a.stances.stunner.Stunned,"grasp did not stun");
                        Tick(p,50);
                        Clip(p,"Execute");
                        Pose(p,"Execute",36,115);
                        Tick(p,35);
                        Check(!a.Dead,"premature execution");
                        Place(a,center+IntVec3.West*4);
                        Tick(p,1);
                        Check(!a.Dead && hits.Count==0,"execution followed a displaced target");
                        Place(a,center+IntVec3.East*2);
                        continue;
                    }
                    int impact=name=="Up"?95:112;
                    Pose(p,name,impact,160);
                    Pose(p,name,impact,160,true);
                    Tick(p,impact-1);
                    Check(hits.Count==0,"early scythe");
                    Tick(p,1);
                    Check(hits.Count==2,$"{p.def} {name} missed contact tick {impact}");
                    Tick(p,1);
                    int damage=(p==guard ? 20:0)+(name=="Up"?180:150);
                    Check(hits.Count==2 && hits.All(h=>h.Amount==damage && h.Type==(p==guard?Damage.LC_PaleDamage:Damage.LC_RedDamage)) &&
                        hits.Any(h=>h.Target==a) && hits.Any(h=>h.Target==b),"arc, ally or amount "+p.def+" "+name+" "+string.Join(",",hits));
                }
                Place(p,center+IntVec3.North*2);
            }

            void Charge(Pawn p)
            {
                Place(p,center);
                Ready(p,a);
                Tick(p,1);
                Clip(p,"Raise");
                Tick(p,60); Clip(p,"Charge");
                Tick(p,60); Clip(p,"Aim");
                Check(hits.Count==0,"damage during windup");
            }
            Charge(wand);
            Tick(wand,40); Clip(wand,"Beam");
            Pose(wand,"Beam",28,140);
            Pose(wand,"Beam",28,140,true);
            Check(Field<Pawn>(AI(wand),"enemy")==b,"beam did not select nearest visible target");
            Tick(wand,9); Check(hits.Count==0,"premature beam");
            Tick(wand,1); Tick(wand,20);
            Check(hits.Count==2 && hits.All(h=>h.Target==b && h.Type==Damage.LC_WhiteDamage && h.Amount==40),"beam ticks");
            Place(b,center+IntVec3.West*3);
            Tick(wand,20);
            Check(hits.Count==2 && !Field<bool>(AI(wand),"tracking"),"beam failed to release");
            Place(c,center+IntVec3.East);
            Tick(wand,20);
            Check(hits.Count==3 && hits.Last().Target==c,"beam did not stay at last position");
            Place(wand,center+IntVec3.South*2);
            Place(a,center+IntVec3.East*3);
            Place(b,center+IntVec3.East*6);
            Place(c,center+IntVec3.East*4+IntVec3.North*2);
            Charge(spear);
            Pose(spear,"Aim",30,50);
            Tick(spear,50); Clip(spear,"Dash");
            Pose(spear,"Dash",20,84);
            Pose(spear,"Dash",20,84,true);
            Tick(spear,11);
            Check(hits.Count==0 && spear.Position==center,"early dash");
            var wall=GenSpawn.Spawn(ThingMaker.MakeThing(ThingDefOf.Wall,ThingDefOf.Steel),center+IntVec3.East*8,map);
            for (int i=0;i<42;i++) Tick(spear,1);
            Check(spear.Position==center+IntVec3.East*7,"dash crossed new wall or stopped early: "+(spear.Position-center));
            wall.Destroy();
            Check(hits.Count==2 && hits.Any(h=>h.Target==a) && hits.Any(h=>h.Target==b) &&
                hits.All(h=>h.Type==Damage.LC_BlackDamage && h.Amount==250),"piercing dash "+string.Join(",",hits));
            Tick(spear,31); Clip(spear,"Rest");
            Tick(spear,45); Clip(spear,"Recover");

            Place(scythe,center);
            Place(a,center+IntVec3.East*2);
            for(int i=0;i<60;i++)
            {
                Ready(scythe,a);
                Tick(scythe,1);
                if (Field<string>(AI(scythe),"clip")=="Reach") break;
            }
            Clip(scythe,"Reach");
            Tick(scythe,36); Tick(scythe,50); Tick(scythe,36);
            Check(a.Dead && !b.Dead && !c.Dead && hits.Count==0,"execution must affect only the held victim");
            foreach (var p in new[]{scythe,wand,spear})
            {
                Pose(p,"Kneel",36,60);
                Pose(p,"Fall",210,420);
                Pose(p,"Walk",24,60);
            }
            Inversion(map,boss,guard,heretic);
            Log.Message("[LC17] ADVENT ATTACKS PASS; directional scythes, grasp and escape, single execution, tracking beam, obstructed piercing dash.");
        }
        finally
        {
            harmony.Unpatch(method,HarmonyPatchType.Prefix,harmony.Id);
            hits.Clear();
            subjects.Clear();
            Place(heretic,old);
            Place(boss,oldBoss);
            foreach (var p in targets)
                if(p.Dead) p.Corpse?.Destroy(); else p.Destroy();
        }
    }
}
