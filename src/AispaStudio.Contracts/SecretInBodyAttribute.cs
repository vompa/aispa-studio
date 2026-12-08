namespace AispaStudio.Contracts;

/// <summary>
/// Der Typ trägt ein Geheimnis im Rumpf: Token, Schlüssel, Einmal-Code oder eine Adresse mit Zugangsschlüssel.
/// Die API komprimiert keine Antwort, die einen so gekennzeichneten Typ enthält, auch verschachtelt (ADR 0113, Punkt 3).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct, Inherited = false)]
public sealed class SecretInBodyAttribute : Attribute;
