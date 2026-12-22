using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;

namespace LCAnomalyCore.Render.Weapon
{
    /// <summary>特定 E.G.O. 武器专属绘制与身体姿势求值处理器接口。</summary>
    public interface IEgoWeaponAnimationHandler
    {
        /// <summary>在主线程安全求值当前动画时刻的身体位移与倾角。</summary>
        EgoWeaponBodyPose EvaluateBodyPose(EgoWeaponAnimPlayback playback, float elapsedTicks);

        /// <summary>绘制武器本体及附加部件或残影；返回 true 表示由本处理器接管渲染，跳过原版默认武器绘制。</summary>
        bool TryDrawWeapon(in EgoWeaponDrawContext ctx);

        /// <summary>有前摇的武器可接管本次出手，在接触帧继续原 Verb。其余武器沿用即时判定。</summary>
        bool TryStartMeleeWindup(Pawn attacker, ThingWithComps weapon, Thing target, Verb_MeleeAttack verb) => false;

        /// <summary>原版近战命中判定前触发，包含未命中、闪避、护盾吸收与致命一击。</summary>
        void OnNormalMeleeAttack(Pawn attacker, ThingWithComps weapon, Thing target, Verb_MeleeAttack verb);
    }
}
