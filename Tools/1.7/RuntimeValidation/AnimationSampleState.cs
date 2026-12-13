using System.Reflection;
using LCAnomalyCore.Comp;
using Verse;

namespace LC17Validation;

/// <summary>导出采样帧时临时切换形态，结束后还原。普通验证不写入实体状态。</summary>
internal sealed class AnimationSampleState : IDisposable
{
    private readonly Pawn pawn;
    private readonly string clip;
    private readonly int duration;
    private readonly Rot4 originalRotation;
    private readonly Stack<Action> restores = new();

    public AnimationSampleState(Pawn pawn, AnimationDef anim)
    {
        this.pawn = pawn;
        clip = anim.defName;
        duration = anim.durationTicks;
        originalRotation = pawn.Rotation;
    }

    internal void Face(Rot4 facing)
    {
        pawn.Rotation = facing;
        // 有些侧视骨架看的是 AI 维护的朝向，不直接读取绘制参数。
        foreach (string field in new[] { "facingWest", "facingLeft" })
            if (pawn.GetType().GetField(field, BindingFlags.Instance | BindingFlags.NonPublic) != null)
                Set(pawn, field, facing == Rot4.West);
        if (clip.StartsWith("DerFreischutz_") && clip is not ("DerFreischutz_Idle" or "DerFreischutz_Work"))
            Set(pawn.TryGetComp<CompAbnormality>(), "aimingLeft", facing == Rot4.West);
    }

    private void Set(object obj, string key, object value, Type declaringType = null)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var field = (declaringType ?? obj.GetType()).GetField(key, flags)
            ?? throw new InvalidOperationException($"No field {key} on {obj.GetType()}");
        object old = field.GetValue(obj);
        restores.Push(() => field.SetValue(obj, old));
        field.SetValue(obj, field.FieldType.IsEnum ? Enum.Parse(field.FieldType, (string)value) : value);
    }

    public void Seek(int tick)
    {
        var comp = pawn.TryGetComp<CompAbnormality>();
        if (clip == "AllAroundHelper_Charge")
        {
            // 采样时没有推进组件计时器。前段使用机械臂，蓄力后段才显示锯盘。
            Set(comp, "chargeTicksLeft", Math.Max(1, duration - tick));
            if (pawn.Drawer.renderer.renderTree.rootNode is { } root)
                root.requestRecache = true;
        }
        if (clip.StartsWith("FairyFestival_"))
        {
            Set(pawn, "idlePhaseInitialized", true);
            Set(pawn, "continuousIdlePhase", tick / 60f);
            if (clip.EndsWith("_Feast") || clip.EndsWith("_GiveFairy"))
            {
                Set(pawn, "oneShotIsFeast", clip.EndsWith("_Feast"));
                Set(pawn, "oneShotAnimStartTick", Find.TickManager.TicksGame - tick);
                Set(pawn, "oneShotAnimEndTick", Find.TickManager.TicksGame + 1);
            }
        }
        if (tick != 0) return;
        if (clip is "AllAroundHelper_Lv1_Idle" or "AllAroundHelper_Lv2_Idle")
        {
            Set(comp, "escaped", false);
            Set(comp, "qliphothCountCurrent", clip == "AllAroundHelper_Lv2_Idle" ? 1 : 2, typeof(CompAbnormality));
        }
        // 可见图层由组件状态和动画共同决定。仅在采样期间切换，Dispose 恢复原值。
        if (clip.StartsWith("Schadenfreude_") && !clip.StartsWith("Schadenfreude_Box"))
        {
            Set(comp, "escaped", true);
            Set(comp, "isWatchedActive", true);
            if (clip.EndsWith("SawSpin")) Set(comp, "sawSpinTicksLeft", 20);
            if (clip.EndsWith("SawWindup")) Set(comp, "sawWindupTicksLeft", 20);
            if (clip.EndsWith("SawRetract")) Set(comp, "sawRetractTicksLeft", 20);
            if (clip.EndsWith("DrillAttack")) Set(comp, "drillAttackTicksLeft", 20);
            if (clip.EndsWith("Transform")) Set(comp, "transformTicksLeft", 20);
        }
        if (clip.StartsWith("AllAroundHelper_") && !clip.Contains("_Lv") && !clip.EndsWith("_Work"))
        {
            Set(comp, "escaped", true);
            if (clip.EndsWith("_Spin")) Set(comp, "dashTicksLeft", 12);
            if (clip.EndsWith("_Shutdown")) Set(comp, "shutdownTicksLeft", 20);
        }
        if (clip.StartsWith("Scarecrow_") && !clip.Contains("Contained") ||
            clip.StartsWith("Woodsman_") && !clip.Contains("_Room_") ||
            clip.StartsWith("Cosmos_") && !clip.Contains("Contained") ||
            clip.StartsWith("PunishingBird_Enraged") ||
            clip.StartsWith("NothingThere_") && clip != "NothingThere_DogWork" ||
            clip is "ScorchedGirl_Attack" or "ScorchedGirl_Walk" or "BigBird_Attract" or "BigBird_Deadshot" or "BigBird_Walk"
                or "JudgementBird_Walk" or "JudgementBird_Judgement" or "JudgementBird_Standing")
            Set(comp, "escaped", true);
        if (clip is "DerFreischutz_Ready" or "DerFreischutz_AimHold" or "DerFreischutz_Shoot" or "DerFreischutz_End")
            Set(comp, "animPhase", clip.EndsWith("_Shoot") ? "Shoot" : clip.EndsWith("_End") ? "End" : "Ready");
        if (clip == "Scarecrow_Drink") Set(comp, "drainTicksLeft", 20);
        if (clip == "Woodsman_EatHeart") Set(comp, "eatHeartTicksLeft", 20);
        if (clip == "ScorchedGirl_Attack") Set(comp, "detonationPrimeTicks", 20);
        if (clip.StartsWith("PunishingBird_Enraged")) Set(comp, "isEnraged", true);
        if (clip == "BigBird_Attract") Set(comp, "attractAnimTicks", 20);
        if (clip == "BigBird_Deadshot") Set(comp, "deadshotAnimTicks", 75);
        if (clip == "BigBird_MindAttack") Set(comp, "mindAttackAnimTicks", 20);
        if (clip == "JudgementBird_Judgement")
        {
            Set(comp, "isJudging", true);
            Set(comp, "judgingElapsedTicks", 120);
        }
        if (clip.StartsWith("Funeral_") && clip != "Funeral_Work" && clip != "Funeral_Idle")
        {
            Set(comp, "escaped", true);
            if (clip.StartsWith("Funeral_Coffin"))
                Set(comp, "coffinPhase", clip.EndsWith("Open") ? "Opening" : clip.EndsWith("Close") ? "Closing" : "Loop");
            if (clip == "Funeral_Attack") Set(comp, "attackAnimTicks", 20);
        }
        if (clip.StartsWith("VoidDream_Rooster"))
        {
            Set(comp, "escaped", true);
            Set(comp, "isRoosterForm", true);
        }
        if (clip.StartsWith("Ppodae_Frenzy")) Set(comp, "escaped", true);
        if (clip == "NothingThere_TrueGoodbye") Set(comp, "goodbyeSlashTicks", 10);
        if (clip.StartsWith("NothingThere_Dog") && clip != "NothingThere_DogWork") Set(comp, "currentForm", "Form1_Disguised");
        if (clip.StartsWith("NothingThere_True")) Set(comp, "currentForm", "Form3_TrueForm");
        if (clip.StartsWith("NothingThere_Cocoon")) Set(comp, "currentForm", "Form2_Cocoon");
        if (clip.StartsWith("NothingThere_Disguise"))
        {
            Set(comp, "currentForm", "Form1_Disguised");
            object info = comp.GetType().GetProperty("DisguiseInfo").GetValue(comp);
            Set(info, "victimPawn", pawn.Map.mapPawns.FreeColonistsSpawned.First());
            Set(info, "hasDisguise", true);
            var release = comp.GetType().GetMethod("DestroyDisguiseMaterial", BindingFlags.NonPublic | BindingFlags.Instance);
            restores.Push(() => release.Invoke(comp, null));
            if (comp.GetType().GetMethod("EnsureDisguiseMaterialInitialized").Invoke(comp, null) == null)
                throw new InvalidOperationException("Could not bake the sampled disguise.");
        }
    }

    public void Dispose()
    {
        while (restores.TryPop(out Action restore)) restore();
        pawn.Rotation = originalRotation;
    }
}
