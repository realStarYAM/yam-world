using System;

namespace Unity.IL2CPP.CompilerServices
{
    /// Attribut lu par IL2CPP, tel que Unity le documente. Réservé aux boucles dont tous les indices sont bornés d'avance.
    enum Option { NullChecks = 1, ArrayBoundsChecks = 2, DivideByZeroChecks = 3 }

    [AttributeUsage(AttributeTargets.Assembly | AttributeTargets.Struct | AttributeTargets.Class | AttributeTargets.Method | AttributeTargets.Property | AttributeTargets.Delegate, AllowMultiple = true)]
    class Il2CppSetOptionAttribute : Attribute
    {
        public Option Option { get; }
        public object Value { get; }
        public Il2CppSetOptionAttribute(Option option, object value) { Option = option; Value = value; }
    }
}
