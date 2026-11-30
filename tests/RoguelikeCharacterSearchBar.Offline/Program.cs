using System;
using RoguelikeCharacterSearchBar;

internal static class Program
{
    private static int total;
    private static int failures;

    private static void Check(string name, bool ok)
    {
        total++;
        if (ok) { Console.WriteLine("PASS " + name); return; }
        failures++;
        Console.WriteLine("FAIL " + name);
    }

    private static int Main()
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        // ---- consulta x campos
        Check("consulta vazia aceita tudo", SearchQuery.Matches("", "Arthur", "Monge", "Monk"));
        Check("consulta so espacos aceita tudo", SearchQuery.Matches("   ", "Arthur", "Monge", "Monk"));
        Check("monge acha classe localizada", SearchQuery.Matches("monge", "Arthur", "Monge", "Monk"));
        Check("MONGE maiuscula acha", SearchQuery.Matches("MONGE", "Arthur", "Monge", "Monk"));
        Check("monk acha o nome cru Monk", SearchQuery.Matches("monk", "Arthur", "Monge", "Monk"));
        Check("mong parcial acha Monge", SearchQuery.Matches("mong", "Arthur", "Monge", "Monk"));
        Check("arthur acha o personagem", SearchQuery.Matches("arthur", "Arthur", "Monge", "Monk"));
        Check("shadowbringer acha a classe injetada", SearchQuery.Matches("shadow", "Kael", "Shadowbringer", "Shadowbringer"));
        Check("dois termos precisam casar os dois", SearchQuery.Matches("art monge", "Arthur", "Monge", "Monk"));
        Check("dois termos com um errado nao casa", !SearchQuery.Matches("art merlin", "Arthur", "Monge", "Monk"));
        Check("sem acento acha com acento", SearchQuery.Matches("artur", "Ártur", "Monge", "Monk"));
        Check("cedilha normalizada", SearchQuery.Matches("cacador", "Bia", "Caçador", "Ranger"));
        Check("espaco extra nao atrapalha", SearchQuery.Matches("  art   monge ", "Arthur", "Monge", "Monk"));

        // ---- decisao de visibilidade
        Check("visivel que nao casa esconde", VisibilityFilter.Decide(true, false, false) == VisibilityAction.Hide);
        Check("visivel que casa nao mexe", VisibilityFilter.Decide(true, true, false) == VisibilityAction.None);
        Check("invisivel nativo nao mexe", VisibilityFilter.Decide(false, false, false) == VisibilityAction.None);
        Check("repopulate nativo nao vaza card incompativel", VisibilityFilter.Decide(true, false, true) == VisibilityAction.Hide);
        Check("oculto por nos que casa volta", VisibilityFilter.Decide(false, true, true) == VisibilityAction.Show);

        Console.WriteLine($"{total - failures}/{total} PASS");
        Console.WriteLine(failures == 0 ? "ALL PASS" : "HAS FAILURES");
        return failures == 0 ? 0 : 1;
    }
}
