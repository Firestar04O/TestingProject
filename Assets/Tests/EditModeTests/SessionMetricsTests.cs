using NUnit.Framework;
using UnityEngine;

// Pruebas del registro de desempeño (indicador "desempeño durante el minijuego"),
// de la retroalimentación formativa y del ingreso con contraseña común (guardada como hash).
public class SessionMetricsTests
{
    private float fakeTime;

    private SessionMetrics CreateMetrics()
    {
        fakeTime = 0f;
        return new SessionMetrics(() => fakeTime, "TEST");
    }

    [Test]
    public void RecordChoice_ComputesAccuracyAndDecisionTime()
    {
        var metrics = CreateMetrics();
        metrics.StartAttempt();

        metrics.PresentLevel(0);
        fakeTime = 12f;
        metrics.RecordChoice(DoorType.VerySafe, "Safe1", true, 100f);

        metrics.PresentLevel(1);
        fakeTime = 20f;
        metrics.RecordChoice(DoorType.VeryFake, "Fake2", false, 100f);

        Assert.That(metrics.Choices, Is.EqualTo(2));
        Assert.That(metrics.CorrectChoices, Is.EqualTo(1));
        Assert.That(metrics.Accuracy, Is.EqualTo(0.5f).Within(0.001f));

        SessionEvent lastChoice = metrics.Events[metrics.Events.Count - 1];
        Assert.That(lastChoice.level, Is.EqualTo(2));
        Assert.That(lastChoice.decisionSeconds, Is.EqualTo(8f).Within(0.001f));
    }

    [Test]
    public void RecordScan_CountsScansBeforeDecision()
    {
        var metrics = CreateMetrics();
        metrics.PresentLevel(0);

        metrics.RecordScan(DoorType.VeryFake, "Fake1", false);
        metrics.RecordScan(DoorType.VerySafe, "Safe1", true);
        metrics.RecordChoice(DoorType.VerySafe, "Safe1", true, 100f);

        SessionEvent choice = metrics.Events[metrics.Events.Count - 1];
        Assert.That(choice.scansBeforeDecision, Is.EqualTo(2));
        Assert.That(metrics.Scans, Is.EqualTo(2));
    }

    [Test]
    public void PresentLevel_ResetsScanCountForNewLevel()
    {
        var metrics = CreateMetrics();
        metrics.PresentLevel(0);
        metrics.RecordScan(DoorType.VeryFake, "Fake1", false);

        metrics.PresentLevel(1);
        metrics.RecordChoice(DoorType.VerySafe, "Safe2", true, 100f);

        SessionEvent choice = metrics.Events[metrics.Events.Count - 1];
        Assert.That(choice.scansBeforeDecision, Is.Zero);
    }

    [Test]
    public void ToCsv_HasHeaderAndOneRowPerEvent_WithoutPersonalData()
    {
        var metrics = CreateMetrics();
        metrics.StartAttempt();
        metrics.PresentLevel(0);
        metrics.RecordChoice(DoorType.VerySafe, "Safe1", true, 100f);
        metrics.Complete();

        string[] lines = metrics.ToCsv().Trim().Split('\n');

        Assert.That(lines[0].Trim(), Is.EqualTo(SessionMetrics.CsvHeader));
        Assert.That(lines.Length, Is.EqualTo(1 + metrics.Events.Count));
        StringAssert.DoesNotContain("gato", metrics.ToCsv());
        StringAssert.DoesNotContain("123456789", metrics.ToCsv());
    }

    [Test]
    public void ToJson_ContainsSummaryAndEvents()
    {
        var metrics = CreateMetrics();
        metrics.PresentLevel(0);
        metrics.RecordTimeout(100f);

        var report = JsonUtility.FromJson<SessionReport>(metrics.ToJson());

        Assert.That(report.sessionCode, Is.EqualTo("TEST"));
        Assert.That(report.timeouts, Is.EqualTo(1));
        Assert.That(report.events.Count, Is.EqualTo(metrics.Events.Count));
    }

    [Test]
    public void FeedbackCatalog_ExplainsEveryEvidenceSpriteInTheProject()
    {
        string[] sprites =
        {
            "Safe1", "Safe2", "Safe3",
            "Intermediate1", "Intermediate2", "Intermediate3",
            "Fake1", "Fake2", "Fake3"
        };

        foreach (string sprite in sprites)
            Assert.That(SecurityFeedbackCatalog.HasSpecificExplanation(sprite), Is.True,
                $"Falta la explicación formativa para la evidencia {sprite}.");
    }

    [Test]
    public void FeedbackCatalog_FallsBackToGenericTextForUnknownEvidence()
    {
        Assert.That(SecurityFeedbackCatalog.GetExplanation(DoorType.VeryFake, "NuevaEvidencia"),
            Is.EqualTo(SecurityFeedbackCatalog.GenericFake));
        Assert.That(SecurityFeedbackCatalog.GetExplanation(DoorType.VerySafe, null),
            Is.EqualTo(SecurityFeedbackCatalog.GenericSafe));
    }

    [Test]
    public void Authentication_AcceptsAnyNameWithSharedPassword_AndRejectsOthers()
    {
        var auth = new GameObject().AddComponent<AuthenticationManager>();

        Assert.That(auth.ValidateLogin("Ana Torres", "admin"), Is.True);
        Assert.That(auth.ValidateLogin("cualquier nombre", "admin"), Is.True);
        Assert.That(auth.ValidateLogin("Ana", "Admin"), Is.False, "La contraseña distingue mayúsculas.");
        Assert.That(auth.ValidateLogin("Ana", "admin1"), Is.False);
        Assert.That(auth.ValidateLogin("", "admin"), Is.False, "Sin nombre no se entra.");
        Assert.That(auth.ValidateLogin("   ", "admin"), Is.False);
        Assert.That(auth.ValidateLogin(null, null), Is.False);

        Object.DestroyImmediate(auth.gameObject);
    }

    [Test]
    public void ScannerSystem_LimitsScansPerLevel_WhenConfigured()
    {
        var scanner = new GameObject().AddComponent<ScannerSystem>();

        Assert.That(scanner.HasScansLeft, Is.True, "Por defecto los escaneos son ilimitados.");

        scanner.SetMaxScansPerLevel(1);
        Assert.That(scanner.HasScansLeft, Is.True);

        scanner.ResetLevelScans();
        Assert.That(scanner.ScansUsedThisLevel, Is.Zero);

        Object.DestroyImmediate(scanner.gameObject);
    }
}
