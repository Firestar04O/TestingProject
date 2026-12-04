using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class TabletFocusController : MonoBehaviour
{
    [Header("Focus Transform")]
    [SerializeField] private Vector3 focusedLocalPosition;
    [SerializeField] private Vector3 focusedLocalEulerRotation;
    [SerializeField] private Vector3 focusedLocalScale = Vector3.one;

    [Header("Transition")]
    [Tooltip("Si está desactivado, Tab no mueve la tableta: solo abre el visor del correo en pantalla.")]
    [SerializeField] private bool moveTabletOnFocus = false;
    [SerializeField] private float moveSpeed = 10f;
    [SerializeField] private GameObject crosshair;

    private Vector3 defaultLocalPosition;
    private Quaternion defaultLocalRotation;
    private Vector3 defaultLocalScale;

    private Vector3 targetLocalPosition;
    private Quaternion targetLocalRotation;
    private Vector3 targetLocalScale;

    private bool isFocused;
    private Coroutine moveRoutine;

    private void Awake()
    {
        defaultLocalPosition = transform.localPosition;
        defaultLocalRotation = transform.localRotation;
        defaultLocalScale = transform.localScale;

        targetLocalPosition = defaultLocalPosition;
        targetLocalRotation = defaultLocalRotation;
        targetLocalScale = defaultLocalScale;

        HideTablet();
    }

    public void ShowTablet()
    {
        gameObject.SetActive(true);
        ResetFocus();
    }

    public void HideTablet()
    {
        ResetFocus();
        gameObject.SetActive(false);
    }

    public void OnTabPressed(InputAction.CallbackContext context)
    {
        if (!context.performed)
            return;

        if (!gameObject.activeSelf)
            return;

        ToggleFromInput();
    }

    /// <summary>Tab o clic derecho: activa o desactiva el «modo ampliar».</summary>
    public void ToggleFromInput()
    {
        if (!gameObject.activeSelf)
            return;

        // Con el tutorial, la ayuda, el menú o un cuestionario abiertos, no se abre el visor.
        if (GameplayHotkeys.AnyOverlay)
            return;

        ToggleFocus();
    }

    /// <summary>True si el modo ampliar está activo (el correo se agranda cuando se apunta a una puerta).</summary>
    public bool ExpandMode => isFocused;

    // Mira del modo ampliar: un marco de esquinas [ ] en lugar de la cruz.
    private GameObject expandReticle;

    private void Update()
    {
        if (crosshair == null)
            return;

        if (expandReticle == null)
            expandReticle = BuildExpandReticle();

        // Cruz: modo normal. Marco: modo ampliar. Ninguna mientras el correo ampliado tapa la pantalla.
        bool imageOnScreen = EvidenceViewerUI.IsShowingImage;
        bool showCross = !isFocused && !imageOnScreen;
        bool showFrame = isFocused && !imageOnScreen && gameObject.activeInHierarchy;
        if (crosshair.activeSelf != showCross)
            crosshair.SetActive(showCross);
        if (expandReticle != null && expandReticle.activeSelf != showFrame)
            expandReticle.SetActive(showFrame);

        if (showFrame)
        {
            float pulse = 1f + 0.06f * Mathf.Sin(Time.unscaledTime * 4f);
            expandReticle.transform.localScale = Vector3.one * pulse;
        }
    }

    private void OnDisable()
    {
        if (expandReticle != null)
            expandReticle.SetActive(false);
    }

    private GameObject BuildExpandReticle()
    {
        var parent = crosshair.transform.parent as RectTransform;
        if (parent == null)
            return null;

        var root = new GameObject("MiraAmpliar", typeof(RectTransform));
        root.transform.SetParent(parent, false);
        var r = (RectTransform)root.transform;
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = ((RectTransform)crosshair.transform).anchoredPosition;
        r.sizeDelta = new Vector2(72f, 54f);

        Color c = new Color(0.96f, 0.72f, 0.25f, 0.95f);
        const float len = 18f, thick = 4f;
        foreach (var corner in new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) })
        {
            AddBar(root.transform, corner, new Vector2(len, thick), c);
            AddBar(root.transform, corner, new Vector2(thick, len), c);
        }

        // Punto central pequeño para seguir apuntando con precisión.
        AddBar(root.transform, new Vector2(0.5f, 0.5f), new Vector2(4f, 4f), c);
        root.SetActive(false);
        return root;
    }

    private static void AddBar(Transform parent, Vector2 corner, Vector2 size, Color color)
    {
        var go = new GameObject("Esquina", typeof(RectTransform), typeof(UnityEngine.UI.Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = r.anchorMax = corner;
        r.pivot = corner;
        r.sizeDelta = size;
        var img = go.GetComponent<UnityEngine.UI.Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    private void ToggleFocus()
    {
        isFocused = !isFocused;
        GameAudio.Play(isFocused ? "ampliar_on" : "ampliar_off", 0.7f);

        // Al enfocar, el correo se muestra en grande para que se puedan leer sus señales.
        if (isFocused)
            EvidenceViewerUI.Show();
        else
            EvidenceViewerUI.Hide();

        if (!moveTabletOnFocus)
            return;

        if (isFocused)
        {
            targetLocalPosition = focusedLocalPosition;
            targetLocalRotation = Quaternion.Euler(focusedLocalEulerRotation);
            targetLocalScale = focusedLocalScale;
        }
        else
        {
            targetLocalPosition = defaultLocalPosition;
            targetLocalRotation = defaultLocalRotation;
            targetLocalScale = defaultLocalScale;
        }

        StartMoveRoutine();
    }

    private void ResetFocus()
    {
        isFocused = false;
        EvidenceViewerUI.Hide();
        if (crosshair != null)
            crosshair.SetActive(true);

        targetLocalPosition = defaultLocalPosition;
        targetLocalRotation = defaultLocalRotation;
        targetLocalScale = defaultLocalScale;

        if (moveRoutine != null)
        {
            StopCoroutine(moveRoutine);
            moveRoutine = null;
        }

        transform.localPosition = defaultLocalPosition;
        transform.localRotation = defaultLocalRotation;
        transform.localScale = defaultLocalScale;
    }

    private void StartMoveRoutine()
    {
        if (moveRoutine != null)
            StopCoroutine(moveRoutine);

        moveRoutine = StartCoroutine(MoveRoutine());
    }

    private IEnumerator MoveRoutine()
    {
        while (true)
        {
            transform.localPosition = Vector3.Lerp(
                transform.localPosition,
                targetLocalPosition,
                Time.deltaTime * moveSpeed
            );

            transform.localRotation = Quaternion.Lerp(
                transform.localRotation,
                targetLocalRotation,
                Time.deltaTime * moveSpeed
            );

            transform.localScale = Vector3.Lerp(
                transform.localScale,
                targetLocalScale,
                Time.deltaTime * moveSpeed
            );

            bool positionReached =
                Vector3.Distance(transform.localPosition, targetLocalPosition) < 0.001f;

            bool rotationReached =
                Quaternion.Angle(transform.localRotation, targetLocalRotation) < 0.1f;

            bool scaleReached =
                Vector3.Distance(transform.localScale, targetLocalScale) < 0.001f;

            if (positionReached && rotationReached && scaleReached)
                break;

            yield return null;
        }

        transform.localPosition = targetLocalPosition;
        transform.localRotation = targetLocalRotation;
        transform.localScale = targetLocalScale;

        moveRoutine = null;
    }
}
