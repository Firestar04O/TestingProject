using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pausa del juego compartida por la ayuda (F1) y el menú (Esc).
/// Detiene el tiempo del juego (reloj, esperas, escaneo), congela al jugador y libera el cursor;
/// al reanudar devuelve al jugador exactamente al estado previo (si estaba en un cuestionario,
/// sigue congelado). Varios dueños pueden pedir la pausa; se reanuda cuando el último la suelta.
/// </summary>
public static class GamePause
{
    private static readonly HashSet<string> owners = new HashSet<string>();
    private static float savedTimeScale = 1f;
    private static PlayerStateSnapshot snapshot;

    public static bool IsPaused => owners.Count > 0;
    public static bool IsPausedBy(string owner) => owners.Contains(owner);

    public static void Pause(string owner)
    {
        if (owners.Contains(owner))
            return;

        if (owners.Count == 0)
        {
            if (ScannerSystem.Instance != null)
                ScannerSystem.Instance.CancelScan();

            snapshot = PlayerStateSnapshot.Capture();
            savedTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            PlayerFreeze.Set(true);
        }

        owners.Add(owner);
    }

    public static void Resume(string owner)
    {
        if (!owners.Remove(owner) || owners.Count > 0)
            return;

        Time.timeScale = savedTimeScale;
        snapshot?.Restore();
        snapshot = null;
    }

    /// <summary>Quita toda pausa (al cambiar de escena).</summary>
    public static void ResetAll()
    {
        owners.Clear();
        snapshot = null;
        Time.timeScale = 1f;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        owners.Clear();
        snapshot = null;
    }
}

/// <summary>Estado del jugador y del cursor, para restaurarlo tal cual tras una pausa.</summary>
public class PlayerStateSnapshot
{
    private bool canMove = true, canInteract = true, canScan = true, canLook = true;
    private CursorLockMode lockState;
    private bool cursorVisible;

    public static PlayerStateSnapshot Capture()
    {
        var s = new PlayerStateSnapshot();
        var controller = Object.FindFirstObjectByType<PlayerController>();
        var look = Object.FindFirstObjectByType<PlayerLook>();
        if (controller != null)
        {
            s.canMove = controller.CanMove;
            s.canInteract = controller.CanInteract;
            s.canScan = controller.CanScan;
        }
        if (look != null)
            s.canLook = look.CanLook;
        s.lockState = Cursor.lockState;
        s.cursorVisible = Cursor.visible;
        return s;
    }

    public void Restore()
    {
        var controller = Object.FindFirstObjectByType<PlayerController>();
        var look = Object.FindFirstObjectByType<PlayerLook>();
        var cursor = Object.FindFirstObjectByType<CursorManager>();
        if (controller != null)
        {
            controller.EnableMovement(canMove);
            controller.EnableInteraction(canInteract);
            controller.EnableScanner(canScan);
        }
        if (look != null)
            look.EnableLook(canLook);

        bool gameplay = lockState == CursorLockMode.Locked;
        if (cursor != null)
            cursor.SetMode(gameplay ? CursorModeType.Gameplay : CursorModeType.UI);
        Cursor.lockState = lockState;
        Cursor.visible = cursorVisible;
    }
}
