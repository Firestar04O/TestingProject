using NUnit.Framework;
using UnityEngine;

// Ajustes tras la prueba de juego: login tolerante, controles, reloj, pausa, cuestionarios con tiempo.
public class Phase3Tests
{
    [TestCase("admin")]
    [TestCase("Admin")]
    [TestCase("aDMIN")]
    [TestCase("AdmiN")]
    [TestCase("ADMIN")]
    [TestCase("admín")]
    [TestCase("ádmin")]
    [TestCase("ÁDMÍN")]
    [TestCase("  admin  ")]
    public void Login_AcceptsAdminInAnyCaseOrAccent(string password)
    {
        var auth = new GameObject().AddComponent<AuthenticationManager>();
        Assert.That(auth.ValidateLogin("Ana", password), Is.True, password);
        Object.DestroyImmediate(auth.gameObject);
    }

    [TestCase("admin1")]
    [TestCase("admn")]
    [TestCase("adm in")]
    [TestCase("")]
    [TestCase("administrador")]
    public void Login_RejectsOtherPasswords(string password)
    {
        var auth = new GameObject().AddComponent<AuthenticationManager>();
        Assert.That(auth.ValidateLogin("Ana", password), Is.False, password);
        Object.DestroyImmediate(auth.gameObject);
    }

    [Test]
    public void DoorPrompt_SaysChooseThisDoor()
    {
        StringAssert.Contains("Elegir esta puerta", DoorOption.Prompt);
        StringAssert.DoesNotContain("F", DoorOption.Prompt.Replace("<b>", "").Replace("</b>", ""));
    }

    [Test]
    public void Tutorial_MentionsHelpKeyAndMouse()
    {
        StringAssert.Contains("F1", MinigameTutorialUI.TutorialText);
        StringAssert.Contains("clic derecho", MinigameTutorialUI.TutorialText);
        StringAssert.Contains("clic izquierdo", MinigameTutorialUI.TutorialText);
    }

    [Test]
    public void BigTimer_FormatsMinutesAndSeconds()
    {
        Assert.That(VerificationUI.FormatSeconds(45), Is.EqualTo("0:45"));
        Assert.That(VerificationUI.FormatSeconds(9), Is.EqualTo("0:09"));
        Assert.That(VerificationUI.FormatSeconds(75), Is.EqualTo("1:15"));
        Assert.That(VerificationUI.FormatSeconds(-3), Is.EqualTo("0:00"));
    }

    [Test]
    public void Pause_StopsTimeAndRestoresIt_OnlyWhenTheLastOwnerResumes()
    {
        GamePause.ResetAll();
        GamePause.Pause("ayuda");
        GamePause.Pause("menu");
        Assert.That(Time.timeScale, Is.EqualTo(0f));

        GamePause.Resume("ayuda");
        Assert.That(GamePause.IsPaused, Is.True, "El menú sigue abierto.");
        Assert.That(Time.timeScale, Is.EqualTo(0f));

        GamePause.Resume("menu");
        Assert.That(GamePause.IsPaused, Is.False);
        Assert.That(Time.timeScale, Is.EqualTo(1f));
        GamePause.ResetAll();
    }

    [Test]
    public void BackToLogin_WarnsThatProgressIsLost()
    {
        StringAssert.Contains("perderá el progreso", PauseMenuUI.LoseProgressWarning);
    }

    [Test]
    public void Volumes_AreClampedAndAppliedPerChannel()
    {
        float m = GameAudio.MasterVolume, mu = GameAudio.MusicVolume, s = GameAudio.SfxVolume;
        GameAudio.SetVolumes(1.5f, 0.4f, -1f);
        Assert.That(GameAudio.MasterVolume, Is.EqualTo(1f));
        Assert.That(GameAudio.MusicVolume, Is.EqualTo(0.4f).Within(0.0001f));
        Assert.That(GameAudio.SfxVolume, Is.EqualTo(0f));
        GameAudio.SetVolumes(m, mu, s);
    }

    [Test]
    public void Questionnaire_HasTwentySecondsPerEmail_AndUnansweredAreCounted()
    {
        Assert.That(SessionFlowUI.QuestionSeconds, Is.EqualTo(20f));

        var metrics = new SessionMetrics(() => 0f, "TEST", "Ana");
        var pre = new QuestionnaireResult { form = "Pretest" };
        pre.answers.Add(new QuestionnaireAnswer { id = "a", isPhishing = true, answeredPhishing = true, correct = true });
        pre.answers.Add(new QuestionnaireAnswer { id = "b", isPhishing = true, timedOut = true, correct = false, seconds = 20f });
        metrics.RecordQuestionnaire(pre);

        Assert.That(metrics.Pretest.correct, Is.EqualTo(1));
        Assert.That(metrics.Pretest.unanswered, Is.EqualTo(1));

        SessionReport r = metrics.BuildReport();
        Assert.That(SessionArchive.ToSummaryRow(r).Split(',').Length, Is.EqualTo(SessionArchive.SummaryHeader.Split(',').Length));
        StringAssert.Contains("sin responder a tiempo: 1", SessionArchive.ToReadableText(r));
    }

    [Test]
    public void Relocation_MovesThePlayerEvenWithCharacterController_AndFacesTheTarget()
    {
        var player = new GameObject("Jugador");
        player.AddComponent<CharacterController>();
        var target = new GameObject("Punto");
        target.transform.position = new Vector3(20f, 5f, -154f);
        target.transform.rotation = Quaternion.Euler(0f, 270f, 0f);

        ScreenFader.Place(player.transform, target.transform);

        Assert.That(Vector3.Distance(player.transform.position, target.transform.position), Is.LessThan(0.01f));
        Assert.That(Mathf.DeltaAngle(player.transform.eulerAngles.y, 270f), Is.EqualTo(0f).Within(0.1f));
        Assert.That(player.GetComponent<CharacterController>().enabled, Is.True);

        Object.DestroyImmediate(player);
        Object.DestroyImmediate(target);
    }

    [Test]
    public void RoomFlash_UsesGreenForCorrectAndRedForWrong()
    {
        Assert.That(RoomLightFlash.Correct.g, Is.GreaterThan(RoomLightFlash.Correct.r));
        Assert.That(RoomLightFlash.Wrong.r, Is.GreaterThan(RoomLightFlash.Wrong.g));
    }

    [Test]
    public void MouseSensitivity_IsClampedToItsRange()
    {
        float old = GameSettings.MouseSensitivity;
        GameSettings.MouseSensitivity = 10f;
        Assert.That(GameSettings.MouseSensitivity, Is.EqualTo(GameSettings.MaxSensitivity));
        GameSettings.MouseSensitivity = 0f;
        Assert.That(GameSettings.MouseSensitivity, Is.EqualTo(GameSettings.MinSensitivity));
        GameSettings.MouseSensitivity = old;
    }

    [Test]
    public void MovementCard_ExplainsMovementControls_AndLocksTheButtonForAFewSeconds()
    {
        foreach (string key in new[] { "W A S D", "Shift", "Mouse", "clic izquierdo", "Esc" })
            StringAssert.Contains(key, SessionFlowController.MovementInstructions);
        Assert.That(SessionFlowUI.CardReadSeconds, Is.InRange(2f, 5f));
    }

    [Test]
    public void MinigameTutorial_LocksContinueForThreeSeconds()
    {
        Assert.That(MinigameTutorialUI.ReadSeconds, Is.EqualTo(3f));
    }

    [Test]
    public void TabKey_LooksLitWhenExpandModeIsOn()
    {
        StringAssert.Contains("<mark", TabletUI.ScanHint(1, 1, true));
        StringAssert.DoesNotContain("<mark", TabletUI.ScanHint(1, 1, false));
        Assert.That(Resources.Load<AudioClip>(GameAudio.ResourceFolder + "ampliar_on"), Is.Not.Null);
        Assert.That(Resources.Load<AudioClip>(GameAudio.ResourceFolder + "ampliar_off"), Is.Not.Null);
    }

    [Test]
    public void ScanResult_ColorsTheEmailFrame_UntilTheNextRound()
    {
        var tex = new Texture2D(4, 4);
        Sprite a = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.zero);
        Sprite b = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.zero);

        EvidenceViewerUI.ClearScanResults();
        Assert.That(EvidenceViewerUI.FrameColorFor(a), Is.EqualTo(EvidenceViewerUI.FrameDefault));

        EvidenceViewerUI.MarkScanned(a, false);
        Assert.That(EvidenceViewerUI.FrameColorFor(a), Is.EqualTo(EvidenceViewerUI.FrameUnsafe));
        Assert.That(EvidenceViewerUI.FrameColorFor(b), Is.EqualTo(EvidenceViewerUI.FrameDefault), "Solo el correo escaneado.");

        EvidenceViewerUI.ClearScanResults();
        Assert.That(EvidenceViewerUI.FrameColorFor(a), Is.EqualTo(EvidenceViewerUI.FrameDefault));
        Object.DestroyImmediate(tex);
    }

    [Test]
    public void Sprint_FeedbackIsSubtle()
    {
        Assert.That(SprintFeedback.ExtraFov, Is.InRange(4f, 10f));
        Assert.That(SprintFeedback.VignetteAlpha, Is.LessThanOrEqualTo(0.7f));
    }
}
