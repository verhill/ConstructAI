namespace ConstructAI.Domain.Enums;

/// <summary>Anger typen av kunskapskälla i bygglovskunskapsbasen.</summary>
public enum KnowledgeSourceType
{
    /// <summary>Plan- och bygglagen</summary>
    PBL,

    /// <summary>Plan- och byggförordningen</summary>
    PBF,

    /// <summary>Boverkets byggregler</summary>
    BBR,

    /// <summary>Kommunal detaljplan</summary>
    Detaljplan,

    /// <summary>Kommunal översiktsplan</summary>
    Oversiktsplan,

    /// <summary>Vägledande prejudikat från Mark- och miljödomstolen</summary>
    Prejudikat
}
