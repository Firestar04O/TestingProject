using System.Reflection;
using NUnit.Framework;
using UnityEngine;

// Congelamiento del jugador durante el tutorial y restauración al continuar.
public class TutorialFreezeTests
{
    private GameObject root;
    private MinigameTutorialUI tutorial;
    private PlayerController controller;
    private PlayerLook look;

    private static void SetField(object target, string name, object value)
    {
        target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).SetValue(target, value);
    }

    [SetUp]
    public void SetUp()
    {
        root = new GameObject("TutorialTest");
        var panel = new GameObject("Panel");
        panel.transform.SetParent(root.transform);
        panel.SetActive(false);

        tutorial = root.AddComponent<MinigameTutorialUI>();
        controller = root.AddComponent<PlayerController>();
        look = root.AddComponent<PlayerLook>();

        SetField(tutorial, "panel", panel);
        SetField(tutorial, "playerController", controller);
        SetField(tutorial, "playerLook", look);
    }

    [TearDown]
    public void TearDown()
    {
        tutorial.Hide();
        Object.DestroyImmediate(root);
    }

    [Test]
    public void Show_FreezesMovementLookInteractionAndScanner()
    {
        tutorial.Show(null);

        Assert.That(tutorial.IsOpen, Is.True);
        Assert.That(MinigameTutorialUI.AnyOpen, Is.True);
        Assert.That(controller.CanMove, Is.False);
        Assert.That(controller.CanInteract, Is.False);
        Assert.That(controller.CanScan, Is.False);
        Assert.That(look.CanLook, Is.False);
        Assert.That(controller.IsSprinting, Is.False, "No se puede correr mientras el jugador está congelado.");
    }

    [Test]
    public void Continue_RestoresControl_AndRunsTheNextStepOnce()
    {
        int calls = 0;
        tutorial.Show(() => calls++);

        // Los primeros 3 segundos el botón está bloqueado para que se lean las reglas.
        Assert.That(tutorial.IsLocked, Is.True);
        tutorial.Continue();
        Assert.That(calls, Is.EqualTo(0), "No se puede continuar antes de tiempo.");

        typeof(MinigameTutorialUI).GetField("unlockAt", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)
            .SetValue(tutorial, 0f);
        tutorial.Continue();
        tutorial.Continue(); // un segundo Enter no debe repetir el paso

        Assert.That(calls, Is.EqualTo(1));
        Assert.That(tutorial.IsOpen, Is.False);
        Assert.That(MinigameTutorialUI.AnyOpen, Is.False);
        Assert.That(controller.CanMove, Is.True);
        Assert.That(controller.CanInteract, Is.True);
        Assert.That(controller.CanScan, Is.True);
        Assert.That(look.CanLook, Is.True);
    }
}
