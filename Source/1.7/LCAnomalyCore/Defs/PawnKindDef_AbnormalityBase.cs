using Verse;

namespace LCAnomalyCore.Defs
{
    /// <summary>
    /// LC异想体PawnKind基类
    /// </summary>
    public abstract class PawnKindDef_AbnormalityBase : PawnKindDef
    {
        // A newly contained or summoned entity should not receive random scars from its generated age.
        protected PawnKindDef_AbnormalityBase()
        {
            allowOldAgeInjuries = false;
        }
    }
}
