using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using LCAnomalyCore.Damage;
using Verse;

namespace LCAnomalyCore.Patch
{
    [HarmonyPatch(typeof(Projectile), "ImpactSomething")]
    internal static class Patch_Projectile_ImpactSomething_FourColor
    {
        // 1.7 在远距离命中倒地的预定目标时还会单独掷一次 50%。只替换这一处，
        // 不改变穿过其它单位、误伤或落点另选目标时的原版判定。
        [HarmonyPriority(Priority.Last)]
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var code = new List<CodeInstruction>(instructions);
            var chance = AccessTools.Method(typeof(Rand), nameof(Rand.Chance), new[] { typeof(float) });
            // VEF 可在 0.5 和 Rand.Chance 之间插入修正器。以本分支的调试文本定位，
            // 保留其它模组计算出的机会，并且不碰后面误伤其它单位的 Rand.Chance。
            int miss = code.FindIndex(i => i.opcode == OpCodes.Ldstr && i.operand as string == "miss-laying");
            for (int i = miss - 1; i >= 0 && i >= miss - 8; i--)
            {
                if (!code[i].Calls(chance))
                    continue;

                code[i].operand = AccessTools.Method(typeof(Patch_Projectile_ImpactSomething_FourColor), nameof(PassPostureCheck));
                code.Insert(i, new CodeInstruction(OpCodes.Ldarg_0).MoveLabelsFrom(code[i]));
                return code;
            }
            Log.Warning("[LC] Projectile.ImpactSomething: prone target check not found.");
            return code;
        }

        private static bool PassPostureCheck(float chance, Projectile projectile)
        {
            if (projectile.usedTarget.HasThing && projectile.usedTarget.Thing == projectile.intendedTarget.Thing
                && (projectile.HitFlags & ProjectileHitFlags.IntendedTarget) != 0
                && LCCombatAccuracy.TryResolveAttack(projectile.Launcher, projectile.EquipmentDef, out _, out _))
                return true;
            return Rand.Chance(chance);
        }
    }
}
