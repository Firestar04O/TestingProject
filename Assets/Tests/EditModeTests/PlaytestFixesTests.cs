using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>Cambios tras las pruebas con participantes (diciembre 2026).</summary>
public class PlaytestFixesTests
{
    private string folder;

    [SetUp]
    public void SetUp()
    {
        folder = Path.Combine(Path.GetTempPath(), "tv_test_" + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
    }

    [TearDown]
    public void TearDown()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, true);
        EvidenceViewerUI.ClearScanResults();
    }

    [Test]
    public void ParticipantNumber_NormalizesToDigits()
    {
        Assert.AreEqual("12", SessionArchive.NormalizeParticipantNumber(" 012 "));
        Assert.AreEqual("7", SessionArchive.NormalizeParticipantNumber("N.° 7"));
        Assert.AreEqual("", SessionArchive.NormalizeParticipantNumber("abc"));
        Assert.AreEqual("0", SessionArchive.NormalizeParticipantNumber("000"));
    }

    [Test]
    public void NextParticipantNumber_EmptyFolder_IsOne()
    {
        Assert.AreEqual(1, SessionArchive.NextParticipantNumber(folder));
    }

    [Test]
    public void NextParticipantNumber_OldSummaryWithoutNumbers_CountsRows()
    {
        string old = "session_id,codigo,nombre\nS-1,AAAA,x\nS-2,BBBB,y\n";
        File.WriteAllText(Path.Combine(folder, SessionArchive.SummaryFileName), old);
        Assert.AreEqual(3, SessionArchive.NextParticipantNumber(folder));
    }

    [Test]
    public void SummaryRow_HasParticipantColumn_AndIsReadBack()
    {
        var report = new SessionReport { sessionId = "S-1", sessionCode = "AAAA", participantName = "Ana", participantNumber = "15" };
        string row = SessionArchive.ToSummaryRow(report);
        Assert.AreEqual(SessionArchive.SummaryHeader.Split(',').Length, SessionArchive.SplitCsvLine(row).Count);

        File.WriteAllText(Path.Combine(folder, SessionArchive.SummaryFileName), SessionArchive.SummaryHeader + "\n" + row + "\n");
        Assert.IsTrue(SessionArchive.UsedParticipantNumbers(folder).Contains("15"));
        Assert.AreEqual(16, SessionArchive.NextParticipantNumber(folder));
    }

    [Test]
    public void UpgradeSummaryHeader_AddsNewColumnsKeepingRows()
    {
        string oldHeader = SessionArchive.SummaryHeader.Substring(0, SessionArchive.SummaryHeader.LastIndexOf(','));
        string path = Path.Combine(folder, SessionArchive.SummaryFileName);
        File.WriteAllText(path, oldHeader + "\nfila1\n");
        SessionArchive.UpgradeSummaryHeader(path);
        string[] lines = File.ReadAllLines(path);
        Assert.AreEqual(SessionArchive.SummaryHeader, lines[0].TrimStart('﻿'));
        Assert.AreEqual("fila1", lines[1]);
    }

    [Test]
    public void Metrics_KeepsParticipantNumber()
    {
        var m = new SessionMetrics(() => 0f, "ABCD", "Ana", "009");
        Assert.AreEqual("9", m.BuildReport().participantNumber);
    }

    [Test]
    public void Questionnaire_HasMinimumReadTime()
    {
        Assert.GreaterOrEqual(SessionFlowUI.QuestionMinSeconds, 2f);
        Assert.Less(SessionFlowUI.QuestionMinSeconds, SessionFlowUI.QuestionSeconds);
        Assert.GreaterOrEqual(SessionFlowUI.FinalReadSeconds, 3f);
    }

    [Test]
    public void Sus_KeepsStandardScaleWithNeutralLabel()
    {
        StringAssert.Contains("No estoy seguro", SessionFlowUI.SusNeutralLabel);
        // El puntaje SUS no cambia: todo en 3 da 50.
        Assert.AreEqual(50, QuestionnaireScoring.Sus(new[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3 }));
    }

    [Test]
    public void DoorPrompt_ShowsScanResult()
    {
        var tex = new Texture2D(4, 4);
        Sprite email = Sprite.Create(tex, new Rect(0, 0, 4, 4), Vector2.zero);
        Assert.AreEqual(DoorOption.Prompt, DoorOption.PromptFor(email));

        EvidenceViewerUI.MarkScanned(email, false);
        StringAssert.Contains("PHISHING", DoorOption.PromptFor(email));

        EvidenceViewerUI.MarkScanned(email, true);
        StringAssert.Contains("SEGURA", DoorOption.PromptFor(email));

        Object.DestroyImmediate(email);
        Object.DestroyImmediate(tex);
    }

    [Test]
    public void ScanLabel_Texts()
    {
        Assert.AreEqual("PHISHING", DoorScanLabel.TextFor(false));
        Assert.AreEqual("SEGURO", DoorScanLabel.TextFor(true));
    }

    [Test]
    public void Objective_SaysChooseSafeEmail()
    {
        StringAssert.Contains("SEGURO", VerificationUI.ObjectiveText);
    }

    [Test]
    public void FarReading_DoesNotSeeDoorBehindWall()
    {
        var door = GameObject.CreatePrimitive(PrimitiveType.Cube);
        door.transform.position = new Vector3(0, 0, 10);
        door.AddComponent<DoorOption>();
        Physics.SyncTransforms();

        var ray = new Ray(Vector3.zero, Vector3.forward);
        Assert.IsNotNull(PlayerInteractor.FindDoorInSight(ray, 30f, ~0));

        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wall.transform.position = new Vector3(0, 0, 5);
        Physics.SyncTransforms();
        Assert.IsNull(PlayerInteractor.FindDoorInSight(ray, 30f, ~0));

        Object.DestroyImmediate(wall);
        Object.DestroyImmediate(door);
    }
}

public class PlaytestFixes2Tests
{
    [Test]
    public void ScanHint_NoScans_TurnsScanRed()
    {
        StringAssert.Contains("#E06060><b>F</b> escanear", TabletUI.ScanHint(0, 1, false));
        StringAssert.DoesNotContain("#E06060><b>F</b> escanear", TabletUI.ScanHint(1, 1, false));
    }

    [Test]
    public void Flash_RemembersText()
    {
        EvidenceViewerUI.Flash(EvidenceViewerUI.NoScansLeft, warning: true);
        Assert.AreEqual("No te quedan escaneos", EvidenceViewerUI.LastCallout);
        var v = Object.FindFirstObjectByType<EvidenceViewerUI>();
        if (v != null) Object.DestroyImmediate(v.gameObject);
    }

    [Test]
    public void Sweep_FillsFromStart()
    {
        var root = new GameObject("r", typeof(RectTransform));
        var line = new GameObject("l", typeof(RectTransform)).GetComponent<RectTransform>();
        var trail = new GameObject("t", typeof(RectTransform)).GetComponent<RectTransform>();
        DoorScanSweep.SetProgress(line, trail, 0.4f, downward: true);
        Assert.AreEqual(1f, trail.anchorMax.y, 1e-4);
        Assert.AreEqual(0.6f, trail.anchorMin.y, 1e-4);
        DoorScanSweep.SetProgress(line, trail, 0.4f, downward: false);
        Assert.AreEqual(0f, trail.anchorMin.y, 1e-4);
        Assert.AreEqual(0.4f, trail.anchorMax.y, 1e-4);
        Object.DestroyImmediate(root); Object.DestroyImmediate(line.gameObject); Object.DestroyImmediate(trail.gameObject);
    }
}

public class FeedbackVideoTests
{
    [Test]
    public void WrongVideo_OnlyMatchesDomainSignal()
    {
        Assert.IsTrue(FeedbackVideo.WrongVideoMatches(new[] { "dominio" }));
        Assert.IsTrue(FeedbackVideo.WrongVideoMatches(new[] { "urgencia", "Dominio falso" }));
        Assert.IsFalse(FeedbackVideo.WrongVideoMatches(new[] { "urgencia", "pedido de datos" }));
        Assert.IsFalse(FeedbackVideo.WrongVideoMatches(null));
    }

    [Test]
    public void Videos_AreInResources()
    {
        Assert.IsNotNull(Resources.Load<UnityEngine.Video.VideoClip>(FeedbackVideo.CorrectClip));
        Assert.IsNotNull(Resources.Load<UnityEngine.Video.VideoClip>(FeedbackVideo.WrongClip));
    }
}
