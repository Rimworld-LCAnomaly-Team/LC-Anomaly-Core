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

        /// <summary>当持握者以该 E.G.O. 武器发动普通近战攻击（含命中、未命中、闪避、护盾吸收与致命一击）时调用，确保必然触发普攻动画。</summary>
        void OnNormalMeleeAttack(Pawn attacker, ThingWithComps weapon, Thing target, Verb_MeleeAttack verb);
    }
}
