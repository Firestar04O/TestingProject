using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Repaso progresivo al perder intentos.
public class ReviewFlowTests
{
    [Test]
    public void ReviewLevel_GrowsWithEachLostAttempt()
    {
        Assert.That(ReviewFlow.LevelForStrikes(1), Is.EqualTo(1), "Básico");
        Assert.That(ReviewFlow.LevelForStrikes(2), Is.EqualTo(2), "Dirigido");
        Assert.That(ReviewFlow.LevelForStrikes(3), Is.EqualTo(3), "Completo");
        Assert.That(ReviewFlow.LevelForStrikes(7), Is.EqualTo(3));
    }

    [Test]
    public void BasicChecklist_CoversTheFourSignals()
    {
        foreach (string word in new[] { "Remitente", "Tono", "Qué te pide", "Enlace" })
            StringAssert.Contains(word, ReviewFlow.BasicChecklist);
    }

    [TestCase("dominio", 1)]
    [TestCase("responder a distinto", 1)]
    [TestCase("enlace engañoso", 1)]
    [TestCase("urgencia", 2)]
    [TestCase("pedido de credenciales", 1)]
    [TestCase("premio", 1)]
    [TestCase("", 0)]
    public void EmailZones_MarkWhereEachSignalIs(string signal, int expectedZones)
    {
        var zones = EmailZones.ForSignal(signal);
        Assert.That(zones.Count, Is.EqualTo(expectedZones));
        foreach (Rect z in zones)
        {
            Assert.That(z.xMin, Is.InRange(0f, 1f));
            Assert.That(z.yMin, Is.InRange(0f, 1f));
            Assert.That(z.xMax, Is.InRange(0f, 1f));
            Assert.That(z.yMax, Is.InRange(0f, 1f));
        }
    }

    [Test]
    public void DomainZone_IsInTheUpperPartOfTheEmail_AndLinkZoneAtTheBottom()
    {
        Assert.That(EmailZones.ForSignal("dominio")[0].center.y, Is.GreaterThan(0.6f));
        Assert.That(EmailZones.ForSignal("enlace engañoso")[0].center.y, Is.LessThan(0.15f));
    }

    [Test]
    public void EveryUnsafeEvidenceInTheBank_HasSignalsThatCanBeMarked()
    {
        string[] guids = AssetDatabase.FindAssets("t:EvidenceData", new[] { "Assets/Evidencias" });
        Assert.That(guids.Length, Is.GreaterThan(0));

        foreach (string guid in guids)
        {
            var e = AssetDatabase.LoadAssetAtPath<EvidenceData>(AssetDatabase.GUIDToAssetPath(guid));
            if (e.type == DoorType.VerySafe)
                continue;

            Assert.That(e.signals, Is.Not.Empty, $"{e.name} no tiene señales.");
            foreach (string s in e.signals)
            {
                Assert.That(EmailZones.ForSignal(s), Is.Not.Empty, $"{e.name}: la señal «{s}» no tiene zona.");
                Assert.That(EmailZones.Hint(s), Is.Not.Empty);
            }
        }
    }

    [Test]
    public void SignalTally_CountsRepeatedSignals()
    {
        var a = ScriptableObject.CreateInstance<EvidenceData>(); a.signals = new[] { "dominio", "urgencia" };
        var b = ScriptableObject.CreateInstance<EvidenceData>(); b.signals = new[] { "dominio" };

        string tally = ReviewFlow.SignalTally(new[] { a, b });

        StringAssert.Contains("<b>dominio</b> (×2)", tally);
        StringAssert.Contains("<b>urgencia</b> (×1)", tally);
        Object.DestroyImmediate(a);
        Object.DestroyImmediate(b);
    }

    [Test]
    public void RecordReview_IsCountedAndSummaryRowMatchesHeader()
    {
        var metrics = new SessionMetrics(() => 0f, "TEST", "Ana");
        metrics.RecordReview(1, 12f);
        metrics.RecordReview(2, 40f);

        SessionReport report = metrics.BuildReport();
        Assert.That(report.reviewsSeen, Is.EqualTo(2));
        Assert.That(SessionArchive.ToSummaryRow(report).Split(',').Length,
            Is.EqualTo(SessionArchive.SummaryHeader.Split(',').Length));
    }
}
