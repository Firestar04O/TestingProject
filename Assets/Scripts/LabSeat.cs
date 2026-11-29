using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// El puesto del participante en el laboratorio: la meta final de la sesión.
/// Se crea en tiempo de ejecución sobre una silla existente (no agrega modelos): un volumen
/// invisible para poder interactuar con E y un marcador flotante «Tu puesto» que mira a la cámara.
/// Al interactuar, la sesión pasa al postest, la SUS y la pantalla final.
/// </summary>
public class LabSeat : MonoBehaviour, IInteractable
{
    public const string Prompt = "Presiona E para sentarte en tu puesto y terminar la sesión.";

    private SessionFlowController flow;
    private Transform marker;
    private Vector3 markerBase;
    private BoxCollider volume;
    private bool active;

    public bool IsActive => active;

    /// <summary>Crea el puesto sobre la silla indicada.</summary>
    public static LabSeat Create(Transform chair, SessionFlowController flow, int layer)
    {
        Bounds bounds = ComputeBounds(chair);

        var go = new GameObject("PuestoDelParticipante");
        go.layer = layer;
        go.transform.position = bounds.center;

        var seat = go.AddComponent<LabSeat>();
        seat.flow = flow;
        seat.volume = go.AddComponent<BoxCollider>();
        seat.volume.isTrigger = true;
        // Un poco más grande que la silla para que sea fácil apuntarle.
        seat.volume.size = new Vector3(bounds.size.x + 3f, bounds.size.y + 4f, bounds.size.z + 3f);
        seat.BuildMarker(new Vector3(bounds.center.x, bounds.max.y + 4.5f, bounds.center.z));
        seat.SetActive(false);
        return seat;
    }

    private static Bounds ComputeBounds(Transform t)
    {
        Renderer[] renderers = t.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0)
            return new Bounds(t.position, new Vector3(4f, 7f, 4f));

        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
            b.Encapsulate(r.bounds);
        return b;
    }

    public void SetActive(bool value)
    {
        active = value;
        if (volume != null)
            volume.enabled = value;
        if (marker != null)
            marker.gameObject.SetActive(value);
    }

    public string GetInteractionPrompt()
    {
        return active ? Prompt : "";
    }

    public void Interact()
    {
        if (!active || flow == null)
            return;

        SetActive(false);
        flow.FinishAtSeat();
    }

    private void BuildMarker(Vector3 position)
    {
        var go = new GameObject("MarcadorTuPuesto", typeof(RectTransform), typeof(Canvas));
        marker = go.transform;
        marker.SetParent(transform, true);
        marker.position = position;
        markerBase = position;

        var canvas = go.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 5;
        var rect = (RectTransform)marker;
        rect.sizeDelta = new Vector2(400f, 220f);
        rect.localScale = Vector3.one * 0.024f;

        var label = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(marker, false);
        var lr = (RectTransform)label.transform;
        lr.anchorMin = new Vector2(0f, 0.45f);
        lr.anchorMax = Vector2.one;
        lr.offsetMin = lr.offsetMax = Vector2.zero;
        var text = label.GetComponent<TextMeshProUGUI>();
        text.text = "TU PUESTO";
        text.fontSize = 64;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.96f, 0.72f, 0.25f);
        text.outlineWidth = 0.2f;
        text.outlineColor = new Color(0.06f, 0.07f, 0.16f);

        // Rombo que apunta a la silla.
        var arrow = new GameObject("Flecha", typeof(RectTransform), typeof(Image));
        arrow.transform.SetParent(marker, false);
        var ar = (RectTransform)arrow.transform;
        ar.anchorMin = ar.anchorMax = new Vector2(0.5f, 0.25f);
        ar.sizeDelta = new Vector2(70f, 70f);
        ar.localRotation = Quaternion.Euler(0f, 0f, 45f);
        arrow.GetComponent<Image>().color = new Color(0.96f, 0.72f, 0.25f);
    }

    private void LateUpdate()
    {
        if (!active || marker == null)
            return;

        marker.position = markerBase + Vector3.up * (Mathf.Sin(Time.time * 2.2f) * 0.35f);

        Camera cam = Camera.main;
        if (cam != null)
        {
            Vector3 toCamera = marker.position - cam.transform.position;
            toCamera.y = 0f;
            if (toCamera.sqrMagnitude > 0.001f)
                marker.rotation = Quaternion.LookRotation(toCamera);
        }
    }
}
