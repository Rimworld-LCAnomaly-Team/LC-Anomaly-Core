namespace LCAnomalyCore.Interface;

/// <summary>仅在独立出逃时返回所属出逃单位的 ID。母体和同源子体共享 ID。</summary>
public interface ILCBreachCombatant
{
    int? BreachGroup { get; }
}
