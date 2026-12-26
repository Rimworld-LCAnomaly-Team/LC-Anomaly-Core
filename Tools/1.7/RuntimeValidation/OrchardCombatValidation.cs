using HarmonyLib;
using LCAnomalyCore.Comp;
using LCAnomalyCore.Patch;
using LCAnomalyCore.Util;
using RimWorld;
using Verse;
using Verse.AI;
using Damage = LCAnomalyCore.Defs.DamageDefOf;
using static LC17Validation.GameplayValidation;

namespace LC17Validation;

// Use real escape, target acquisition, windup, contact and movement code. Only
// absorb damage in the probe, so even an unarmoured pawn can record every hit.
internal static class OrchardCombatValidation
{
    private static int Now => GenTicks.TicksGame;
    private static void At(int tick)=>Find.TickManager.DebugSetTicksGame(tick);

    internal static void Verify(Pawn unit)
    {
        var c=unit.GetComp<CompAbnormality>();
        var data=Traverse.Create(c);
        var id=unit.def.defName;
        var map=unit.Map;
        var pos=unit.Position;
        var before=Now;
        var lane=OrchardValidation.Lane(map);
        var a=SpawnValidationColonist(map,lane);
        var b=SpawnValidationColonist(map,lane);
        var hits=new List<(int tick,Pawn target,DamageDef kind,float amount)>();
        int Field(string field)=>data.Field(field).GetValue<int>();
        void Set(string field,object value)=>data.Field(field).SetValue(value);
        string Clip()=>data.Field("clip").GetValue<string>();
        void Check(bool condition,string why)
        {
            if (!condition) throw new InvalidOperationException($"Orchard attack {id} {why} at {Now}, {Clip()}, recorded {string.Join(",",hits)}");
        }
        void Record(Pawn pawn,ref DamageInfo d)
        {
            if (d.Instigator!=unit || d.Amount<=0) return;
            if (pawn==a || pawn==b) hits.Add((Now,pawn,d.Def,d.Amount));
            d.SetAmount(0);
        }
        void Validate(int count,DamageDef color,int low,int high)
        {
            Check(hits.Count==count && hits.All(h=>h.kind==color && h.amount>=low && h.amount<=high),"strike count, color or power");
            hits.Clear();
        }
        var advance=data.Method("TickBreached");
        void Tick(int tick)
        {
            At(tick);
            advance.GetValue();
        }
        void Align(int interval)
        {
            while (!unit.IsHashIntervalTick(interval)) At(Now+1);
        }
        void Place(Pawn p,int step)
        {
            p.Position=lane+IntVec3.East*step;
            p.Notify_Teleported(false,false);
        }
        Patch_Thing_TakeDamage.OnIncomingDamage+=Record;
        try
        {
            Place(unit,0);
            Place(a,1);
            Place(b,10);
            Set("changeAt",0);
            Set("until",Now);
            Set("lastRise",0);
            Set("special",Now+2000);
            Set("pulse",Now+2000);
            Set("enemy",a);
            Align(15);
            var job=data.Method("NextJob").GetValue<Job>();
            Check(job!=null && (job.def!=JobDefOf.Wait || job.expiryInterval>0),"invalid job");
            int start=Now;
            switch (id)
            {
                case "DimensionalRefraction":
                    Tick(start);
                    Place(a,4);
                    for (int i=0;i<=60;i++)
                    {
                        At(start+i);
                        a.health.HealthTick();
                    }
                    Check(hits.Select(h=>h.tick-start).SequenceEqual(new[]{0,12,24,36,48}),"refraction cadence");
                    Validate(5,Damage.LC_RedDamage,40,40);
                    break;
                case "SnowWhiteApple":
                    var fields=map.components.Single(x=>x.GetType().Name=="OrchardEffects");
                    Traverse.Create(fields).Method("GrowVines",unit).GetValue();
                    Place(b,6);
                    Set("roomSince",Now);
                    Set("pulse",Now+240);
                    Tick(start+239);
                    Check(hits.Count==0,"premature vines");
                    Tick(start+240);
                    Check(hits.Count==1 && hits[0].target==a,"vines beyond visible radius");
                    Validate(1,Damage.LC_BlackDamage,20,26);
                    break;
                case "Alriune":
                    Set("pulse",Now);
                    Set("roomSince",Now);
                    for (int i=0;i<900;i+=15)
                    {
                        Tick(start+i);
                        Check(hits.Count==0,"early petals");
                    }
                    Check(Field("stage")==3,"missing third petal");
                    Tick(start+900);
                    Check(hits.Any(h=>h.target==a) && hits[0].tick==start+900 && Field("changeAt")>Now,"curtain timing");
                    Validate(hits.Count,Damage.LC_WhiteDamage,50,70);
                    break;
                case "LC_Sapling":
                    Set("pulse",Now);
                    Tick(start);
                    Check(hits.Any(h=>h.target==a) && Field("pulse")==start+180,"sapling pulse");
                    Validate(hits.Count,Damage.LC_WhiteDamage,10,15);
                    break;
                case "LC_PrinceFriend":
                case "MoonPiano":
                case "CloudedMonk":
                case "ForsakenMurderer":
                    Tick(start);
                    var clip=Clip();
                    int contact=id switch
                    {
                        "LC_PrinceFriend"=>clip=="Hit"?32:52,
                        "MoonPiano"=>56,"CloudedMonk"=>54,_=>35
                    };
                    Check(Field("hitAt")==start+contact && hits.Count==0,"contact scheduling");
                    Tick(start+contact-1);
                    Check(hits.Count==0,"early contact");
                    if (id=="ForsakenMurderer")
                    {
                        Place(a,6);
                        Place(b,1);
                    }
                    Tick(start+contact);
                    Tick(start+contact+1);
                    Check(hits.All(h=>h.tick==start+contact && h.target==(id=="ForsakenMurderer"?b:a)),"wrong target");
                    if (id=="LC_PrinceFriend") Validate(2,Damage.LC_BlackDamage,clip=="Hit"?4:7,clip=="Hit"?6:10);
                    else if (id=="MoonPiano") Validate(1,Damage.LC_RedDamage,14,16);
                    else if (id=="CloudedMonk") Validate(1,Damage.LC_RedDamage,23,23);
                    else Validate(1,Damage.LC_RedDamage,2,4);
                    break;
            }
            if (id is "CloudedMonk" or "MoonPiano" or "Firebird")
            {
                Place(a,4);
                Place(b,8);
                Set("until",Now);
                Set("lastRise",0);
                Set("special",Now);
                Set("enemy",b);
                if (id=="CloudedMonk")
                {
                    var injury=HediffMaker.MakeHediff(DefDatabase<HediffDef>.GetNamed("Bruise"),unit,unit.RaceProps.body.corePart);
                    injury.Severity=135;
                    unit.health.AddHediff(injury);
                }
                Align(15);
                Tick(Now);
                Check(data.Field("charging").GetValue<bool>() && Clip()=="Charge","no charge");
                int end=Now+850;
                while (data.Field("charging").GetValue<bool>() && Now<end)
                {
                    Tick(Now+1);
                    if (Now<Field("dashStart")) Check(hits.Count==0 && unit.Position==lane,"early dash");
                    if (id=="Firebird" && Clip()!="Land") Check(hits.Count==0,"early firebird damage");
                }
                Check(Now<end && hits.Count!=0 && hits[0].target==a,"no dash contact");
                if (id=="CloudedMonk")
                {
                    Check(Clip()=="Eat" && unit.Position.x<lane.x+6 &&
                        Math.Abs(LCEntityHealthUtility.GetTotalInjuryDamage(unit)-15)<.1,"first target stop or healing");
                    Validate(1,Damage.LC_RedDamage,250,250);
                }
                else
                {
                    Check(hits.Count==2 && hits[1].target==b,"not exactly two targets crossed");
                    if (id=="Firebird")
                    {
                        Check(Clip()=="Land" && hits.All(h=>h.tick==Now),"landing damage");
                        Validate(2,Damage.LC_WhiteDamage,90,110);
                    }
                    else Validate(2,Damage.LC_BlackDamage,30,45);
                }
            }
            Log.Message("[LC17] Orchard contact passed "+id);
        }
        finally
        {
            Patch_Thing_TakeDamage.OnIncomingDamage-=Record;
            At(before);
            Set("enemy",null);
            unit.Position=pos;
            unit.Notify_Teleported(false,false);
            a.Destroy();
            b.Destroy();
        }
    }
}
