using AispaStudio.Api.Assistant;
using AispaStudio.Help;

namespace AispaStudio.Api.Tests;

/// <summary>Die KI-Hilfe schlägt im Einzelplatz keine Themen vor, die nur im Server-Betrieb gelten (Kopfangabe <c>betrieb: server</c>, T-110).</summary>
public sealed class AssistantHelpStandaloneTests
{
    [Fact]
    public void Hilfe_Antwort_nennt_im_Einzelplatz_keine_Server_Themen_und_mit_Server_schon()
    {
        var withServer = RoleAssistant.HelpAnswer("WhatsApp verbinden", "WhatsApp verbinden", new HelpContext(), 0);
        var standalone = RoleAssistant.HelpAnswer("WhatsApp verbinden", "WhatsApp verbinden", new HelpContext(Standalone: true), 0);

        Assert.Contains(withServer.Links, l => l.Topic == "stammdaten-whatsapp-verbinden");
        Assert.All(standalone.Links, l => Assert.False(HelpLibrary.IsServerOnly(l.Topic), l.Topic));
    }
}
