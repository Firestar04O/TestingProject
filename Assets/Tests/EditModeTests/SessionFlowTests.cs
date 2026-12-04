using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Fase 2: ingreso con nombre, cuestionarios dentro del juego, SUS, resumen y guardado con consentimiento.
public class SessionFlowTests
{
    private string tempFolder;

    [SetUp]
    public void SetUp()
    {
        tempFolder = Path.Combine(Path.GetTempPath(), "TecsupVerseTest_" + System.Guid.NewGuid().ToString("N"));
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(tempFolder))
            Directory.Delete(tempFolder, true);
        SessionMetricsRecorder.EndSession();
    }

    [Test]
    public void NormalizeName_TrimsCollapsesSpacesAndCapsLength()
    {
        Assert.That(AuthenticationManager.NormalizeName("  Ana   María  "), Is.EqualTo("Ana María"));
        Assert.That(AuthenticationManager.NormalizeName(null), Is.Empty);
        Assert.That(AuthenticationManager.NormalizeName(new string('x', 100)).Length,
            Is.EqualTo(AuthenticationManager.MaxNameLength));
    }

    [Test]
    public void BeginSession_NameReachesTheReport()
    {
        SessionMetricsRecorder.BeginSession("  Luis Paredes ", "ABCD");

        SessionReport report = SessionMetricsRecorder.Current.BuildReport();

        Assert.That(report.participantName, Is.EqualTo("Luis Paredes"));
        Assert.That(report.sessionCode, Is.EqualTo("ABCD"));
        StringAssert.DoesNotContain("admin", JsonUtility.ToJson(report), "La contraseña nunca se registra.");
    }

    [Test]
    public void Sus_ScoresFromZeroToHundred()
    {
        Assert.That(QuestionnaireScoring.Sus(new[] { 5, 1, 5, 1, 5, 1, 5, 1, 5, 1 }), Is.EqualTo(100));
        Assert.That(QuestionnaireScoring.Sus(new[] { 1, 5, 1, 5, 1, 5, 1, 5, 1, 5 }), Is.EqualTo(0));
        Assert.That(QuestionnaireScoring.Sus(new[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3 }), Is.EqualTo(50));
        Assert.That(QuestionnaireScoring.Sus(new[] { 4, 2, 4, 2, 4, 2, 4, 2, 4, 2 }), Is.EqualTo(75));
        Assert.That(QuestionnaireScoring.Sus(new[] { 3, 3, 3 }), Is.EqualTo(-1), "Faltan respuestas.");
        Assert.That(QuestionnaireScoring.Sus(new[] { 0, 3, 3, 3, 3, 3, 3, 3, 3, 6 }), Is.EqualTo(-1), "Fuera de 1..5.");
    }

    [Test]
    public void RecordQuestionnaire_CountsCorrectAnswersPerForm()
    {
        var metrics = new SessionMetrics(() => 0f, "TEST", "Ana");
        var pre = new QuestionnaireResult { form = "Pretest" };
        pre.answers.Add(new QuestionnaireAnswer { id = "a", isPhishing = true, answeredPhishing = true, correct = true });
        pre.answers.Add(new QuestionnaireAnswer { id = "b", isPhishing = false, answeredPhishing = true, correct = false });
        var post = new QuestionnaireResult { form = "Postest" };
        post.answers.Add(new QuestionnaireAnswer { id = "c", isPhishing = true, answeredPhishing = true, correct = true });

        metrics.RecordQuestionnaire(pre);
        metrics.RecordQuestionnaire(post);

        Assert.That(metrics.Pretest.correct, Is.EqualTo(1));
        Assert.That(metrics.Pretest.total, Is.EqualTo(2));
        Assert.That(metrics.Postest.correct, Is.EqualTo(1));
        Assert.That(metrics.Postest.total, Is.EqualTo(1));
    }

    [Test]
    public void LevelSummaries_AndMissedSignals_ComeFromChoices()
    {
        var metrics = new SessionMetrics(() => 0f, "TEST", "Ana");
        metrics.StartAttempt();
        metrics.PresentLevel(0);
        metrics.RecordChoice(DoorType.VerySafe, "N1_Seguro", true, 100f);
        metrics.PresentLevel(1);
        metrics.RecordChoice(DoorType.VeryFake, "N2_Falso", false, 100f, new[] { "urgencia", "dominio" });
        metrics.RecordTimeout(80f);
        metrics.RecordChoice(DoorType.Intermediate, "N2_Dudoso", false, 60f, new[] { "urgencia" });
        metrics.RecordChoice(DoorType.VerySafe, "N2_Seguro", true, 40f);

        var levels = metrics.LevelSummaries();
        Assert.That(levels.Count, Is.EqualTo(2));
        Assert.That(levels[0].solvedFirstTry, Is.True);
        Assert.That(levels[1].solved, Is.True);
        Assert.That(levels[1].solvedFirstTry, Is.False);
        Assert.That(levels[1].wrongChoices, Is.EqualTo(2));
        Assert.That(levels[1].timeouts, Is.EqualTo(1));

        var missed = metrics.MissedSignals();
        Assert.That(missed[0], Is.EqualTo("urgencia (x2)"));
        Assert.That(missed, Does.Contain("dominio"));
    }

    [Test]
    public void Save_WritesJsonTxtAndAppendsOneSummaryRowPerSession()
    {
        var first = new SessionMetrics(() => 0f, "AAAA", "Ana");
        var second = new SessionMetrics(() => 0f, "BBBB", "Luis, \"el profe\"");

        Assert.That(SessionArchive.Save(first, tempFolder), Is.Not.Null);
        Assert.That(SessionArchive.Save(second, tempFolder), Is.Not.Null);

        Assert.That(File.Exists(Path.Combine(tempFolder, first.SessionId + ".json")), Is.True);
        Assert.That(File.Exists(Path.Combine(tempFolder, first.SessionId + ".txt")), Is.True);
        Assert.That(File.ReadAllText(Path.Combine(tempFolder, first.SessionId + ".txt")), Does.Contain("Ana"));

        string[] rows = File.ReadAllLines(Path.Combine(tempFolder, SessionArchive.SummaryFileName));
        Assert.That(rows.Length, Is.EqualTo(3), "Encabezado + una fila por sesión.");
        Assert.That(rows[0], Is.EqualTo(SessionArchive.SummaryHeader));
        Assert.That(rows[2], Does.Contain("\"Luis, \"\"el profe\"\"\""), "Los nombres con comas o comillas se escapan.");
    }

    [Test]
    public void WithoutConsent_NothingIsWritten()
    {
        // «No guardar» solo cierra la sesión; el recorder ya no guarda solo ni al salir.
        SessionMetricsRecorder.BeginSession("Ana");
        SessionMetricsRecorder.Current.Complete();
        Assert.That(SessionMetricsRecorder.SaveCurrent(tempFolder), Is.Null, "En EditMode no se escribe nada.");
        SessionMetricsRecorder.EndSession();

        Assert.That(Directory.Exists(tempFolder), Is.False);
    }

    [Test]
    public void Questionnaires_AreParallelFormsWithEightValidItems_NotUsedInLevels()
    {
        var pre = AssetDatabase.LoadAssetAtPath<QuestionnaireDefinition>("Assets/Cuestionarios/Pretest.asset");
        var post = AssetDatabase.LoadAssetAtPath<QuestionnaireDefinition>("Assets/Cuestionarios/Postest.asset");
        Assert.That(pre, Is.Not.Null);
        Assert.That(post, Is.Not.Null);
        Assert.That(pre.IsValid && post.IsValid, Is.True);
        Assert.That(pre.items.Length, Is.EqualTo(8));
        Assert.That(post.items.Length, Is.EqualTo(8));

        foreach (var form in new[] { pre, post })
        {
            int phishing = 0;
            foreach (var item in form.items)
            {
                if (item.isPhishing) phishing++;
                Assert.That(item.id, Does.Not.StartWith("N"), "Los cuestionarios no deben repetir correos de los niveles.");
            }
            Assert.That(phishing, Is.EqualTo(4), $"{form.form}: 4 legítimos y 4 phishing.");
        }

        var preSignals = new System.Collections.Generic.HashSet<string>();
        var postSignals = new System.Collections.Generic.HashSet<string>();
        foreach (var i in pre.items) if (i.isPhishing) preSignals.Add(i.signal == "responder a distinto" ? "enlace engañoso" : i.signal);
        foreach (var i in post.items) if (i.isPhishing) postSignals.Add(i.signal == "responder a distinto" ? "enlace engañoso" : i.signal);
        Assert.That(postSignals, Is.EquivalentTo(preSignals), "Ambas formas miden las mismas señales.");
    }

    [Test]
    public void SusStatements_HaveTenItems()
    {
        Assert.That(SessionFlowUI.SusStatements.Length, Is.EqualTo(QuestionnaireScoring.SusItemCount));
    }

    [Test]
    public void SessionFlow_DetectsArrivalInsideTheLab()
    {
        var flow = new GameObject().AddComponent<SessionFlowController>();

        Assert.That(flow.IsInsideLab(new Vector3(-20f, 1f, -230f)), Is.True);
        Assert.That(flow.IsInsideLab(new Vector3(0f, 1f, -150f)), Is.False, "Sala de verificación.");
        Assert.That(flow.IsInsideLab(new Vector3(0f, 1f, 0f)), Is.False, "Pasillo.");

        Object.DestroyImmediate(flow.gameObject);
    }

    [Test]
    public void TabletScanHint_AlwaysShowsKeyAndRemainingScans()
    {
        StringAssert.Contains("<b>F</b>", TabletUI.ScanHint(1, 1));
        StringAssert.Contains("1/1", TabletUI.ScanHint(1, 1));
        StringAssert.Contains("0/1", TabletUI.ScanHint(0, 1));
        StringAssert.Contains("ilimitados", TabletUI.ScanHint(0, 0));
        StringAssert.Contains("<b>Tab</b>/<b>clic der.</b> ampliar", TabletUI.ScanHint(1, 1));
        Assert.That(TabletUI.ScanHint(1, 1).IndexOf("Tab"), Is.LessThan(TabletUI.ScanHint(1, 1).IndexOf("escanear")),
            "Tab va antes que F escanear.");
        StringAssert.Contains("<b>F1</b> ayuda", TabletUI.ScanHint(1, 1));
    }

    [Test]
    public void MinigameTutorial_OnlyExplainsMinigameControls()
    {
        StringAssert.DoesNotContain("WASD", MinigameTutorialUI.TutorialText, "WASD y Shift se explican después del pretest.");
        StringAssert.DoesNotContain("Shift", MinigameTutorialUI.TutorialText);
        StringAssert.Contains("F para escanear", MinigameTutorialUI.TutorialText);
    }

    [Test]
    public void LabSeat_IsInactiveUntilVerificationEnds_AndCoversTheChair()
    {
        var chair = GameObject.CreatePrimitive(PrimitiveType.Cube);
        chair.transform.position = new Vector3(-7f, 4f, -252f);
        var flow = new GameObject().AddComponent<SessionFlowController>();

        LabSeat seat = LabSeat.Create(chair.transform, flow, 0);

        Assert.That(seat.IsActive, Is.False);
        Assert.That(seat.GetInteractionPrompt(), Is.Empty);
        Assert.That(seat.GetComponent<BoxCollider>().isTrigger, Is.True, "No debe bloquear el paso.");

        seat.SetActive(true);
        Assert.That(seat.GetInteractionPrompt(), Is.EqualTo(LabSeat.Prompt));
        var box = seat.GetComponent<BoxCollider>();
        var worldBox = new Bounds(seat.transform.TransformPoint(box.center), box.size);
        Assert.That(worldBox.Contains(chair.transform.position), Is.True);

        Object.DestroyImmediate(seat.gameObject);
        Object.DestroyImmediate(flow.gameObject);
        Object.DestroyImmediate(chair);
    }
}
