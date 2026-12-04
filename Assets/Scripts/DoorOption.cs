using UnityEngine;

public class DoorOption : MonoBehaviour, IScannable
{
    [Header("Door Data")]
    [SerializeField] private DoorType doorType;
    [SerializeField] private bool isCorrectDoor;
    [SerializeField] private Sprite evidenceSprite;
    [SerializeField] private EvidenceData evidenceData;

    [Header("Messages")]
    [SerializeField] private string interactionPrompt = "E Abrir / F Escanear";
    [SerializeField] private string scanPrompt = "Mantén F para escanear.";

    [Header("References")]
    [SerializeField] private VerificationManager verificationManager;

    /// <summary>Ángulo máximo (respecto del frente de la puerta) desde el que se puede elegir.</summary>
    public const float FrontAngle = 70f;

    /// <summary>¿La posición está delante de la puerta? (Desde atrás o muy de lado no se puede elegir.)</summary>
    public static bool IsInFront(Transform door, Vector3 position)
    {
        Vector3 to = position - door.position;
        to.y = 0f;
        Vector3 fwd = door.forward;
        fwd.y = 0f;
        if (to.sqrMagnitude < 0.0001f || fwd.sqrMagnitude < 0.0001f)
            return true;
        return Vector3.Angle(fwd, to) <= FrontAngle;
    }

    /// <summary>Lo que se ve al mirar una puerta. El escaneo (F) ya lo indica la tableta.</summary>
    public const string Prompt = "<b>E</b>  Elegir esta puerta";

    // --- Hoja de la puerta (se abre al elegirla; ver FeedbackVideo) ---
    private Transform leaf;
    private Quaternion leafClosed = Quaternion.identity;
    private Vector3 leafMeshCenter;
    private Rect openingLocal;
    private bool leafCached;

    /// <summary>La hoja móvil: el primer hijo con malla (el marco es el propio objeto).</summary>
    public Transform Leaf { get { CacheLeaf(); return leaf; } }
    public Quaternion LeafClosedRotation { get { CacheLeaf(); return leafClosed; } }
    /// <summary>Centro de la malla de la hoja respecto de la bisagra (escala local aplicada, sin rotación).</summary>
    public Vector3 LeafMeshCenter { get { CacheLeaf(); return leafMeshCenter; } }
    /// <summary>Hueco de la puerta en el plano XY local del marco (de la hoja cerrada).</summary>
    public Rect OpeningLocal { get { CacheLeaf(); return openingLocal; } }

    private void Awake()
    {
        CacheLeaf();
    }

    private void CacheLeaf()
    {
        if (leafCached)
            return;
        leafCached = true;
        foreach (Transform child in transform)
        {
            var mf = child.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null)
                continue;
            leaf = child;
            leafClosed = child.localRotation;
            Bounds b = mf.sharedMesh.bounds;
            leafMeshCenter = Vector3.Scale(b.center, child.localScale);
            float xMin = float.MaxValue, xMax = float.MinValue, yMin = float.MaxValue, yMax = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = child.localPosition + child.localRotation * Vector3.Scale(corner, child.localScale);
                xMin = Mathf.Min(xMin, p.x); xMax = Mathf.Max(xMax, p.x);
                yMin = Mathf.Min(yMin, p.y); yMax = Mathf.Max(yMax, p.y);
            }
            openingLocal = Rect.MinMaxRect(xMin, Mathf.Max(0f, yMin), xMax, yMax);
            break;
        }
    }

    /// <summary>Cierra la hoja al instante (las puertas se reutilizan desde un pool).</summary>
    public void CloseLeafInstant()
    {
        if (Leaf != null)
            leaf.localRotation = leafClosed;
    }

    public string GetInteractionPrompt()
    {
        return PromptFor(evidenceSprite);
    }

    /// <summary>Tras escanear, el texto recuerda el resultado (como marcar una mina en el buscaminas).</summary>
    public static string PromptFor(Sprite evidence)
    {
        if (!EvidenceViewerUI.TryGetScanResult(evidence, out bool safe))
            return Prompt;
        return safe
            ? Prompt + "   <color=#5BE08A>· escaneada: SEGURA</color>"
            : Prompt + "   <color=#FF6B6B>· escaneada: PHISHING</color>";
    }

    public void Interact()
    {
        if (verificationManager == null)
        {
            Debug.LogWarning("VerificationManager no asignado.");
            return;
        }

        verificationManager.ChooseDoor(this);
    }

    public string GetScanPrompt()
    {
        return scanPrompt;
    }

    public void OnScanStarted()
    {
        FeedbackUI.Message("Escaneando...", 1f);
    }

    public void OnScanCancelled()
    {
        FeedbackUI.Message("Escaneo cancelado.", 1.5f);
    }

    public void OnScanCompleted()
    {
        if (IsSafe())
            FeedbackUI.Message("Resultado: puerta segura.", 2f);
        else
            FeedbackUI.Message("Resultado: amenaza detectada.", 2f);
    }

    public bool IsSafe()
    {
        return isCorrectDoor;
    }

    public Sprite GetEvidenceSprite()
    {
        return evidenceSprite;
    }

    public bool IsCorrectDoor()
    {
        return isCorrectDoor;
    }

    public DoorType GetDoorType()
    {
        return doorType;
    }

    public void Initialize(DoorType newType, bool correct, Sprite sprite)
    {
        Initialize(newType, correct, sprite, null);
    }

    // La evidencia aporta la explicación y las señales; se reinicia en cada uso porque las puertas se reutilizan (pool).
    public void Initialize(DoorType newType, bool correct, Sprite sprite, EvidenceData evidence)
    {
        CloseLeafInstant();
        doorType = newType;
        isCorrectDoor = correct;
        evidenceSprite = sprite;
        evidenceData = evidence;
    }

    public EvidenceData GetEvidenceData()
    {
        return evidenceData;
    }

    public void SetVerificationManager(VerificationManager manager)
    {
        verificationManager = manager;
    }
}