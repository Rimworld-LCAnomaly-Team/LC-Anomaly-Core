using HarmonyLib;
using LCAnomalyCore.Render.Weapon;
using Verse;

namespace LCAnomalyCore.Patch
{
    /// <summary>只跳过本次专属近战动作的原版前冲，不屏蔽其他单位或受击位移。</summary>
    [HarmonyPatch(typeof(Pawn_DrawTracker), nameof(Pawn_DrawTracker.Notify_MeleeAttackOn))]
    public static class Patch_Pawn_DrawTracker_Notify_MeleeAttackOn
    {
        private static bool Prefix(Pawn ___pawn, Thing __0)
        {
            return !Patch_Verb_MeleeAttack_TryCastShot.IsAnimatedSwing(___pawn, __0)
                && (___pawn == null || !EgoWeaponAnimationManager.IsPlaying(___pawn));
        }
    }
}
