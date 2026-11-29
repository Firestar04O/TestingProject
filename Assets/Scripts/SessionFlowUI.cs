using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Pantallas de la sesión que no son parte del recorrido 3D: pretest, postest, escala SUS
/// y pantalla final con el resumen y la decisión de guardar.
/// Se construye sola en tiempo de ejecución (no hay que armar nada en la escena).
/// Se puede responder con el mouse o con el teclado (1/2 en los correos, 1 a 5 en la SUS).
/// </summary>
public class SessionFlowUI : MonoBehaviour
{
    public static readonly string[] SusStatements =
    {
        "Creo que me gustaría usar este juego con frecuencia.",
        "Encontré el juego innecesariamente complejo.",
        "Pensé que el juego era fácil de usar.",
        "Creo que necesitaría el apoyo de una persona experta para poder usar este juego.",
        "Encontré que las distintas partes del juego estaban bien integradas.",
        "Pensé que había demasiada inconsistencia en el juego.",
        "Imagino que la mayoría de las personas aprendería a usar este juego muy rápidamente.",
        "Encontré el juego muy incómodo de usar.",
        "Me sentí muy seguro(a) usando el juego.",
        "Necesité aprender muchas cosas antes de poder usar este juego."
    };

    private static SessionFlowUI instance;

    public static bool IsOpen => instance != null && instance.root != null && instance.root.activeSelf;

    private GameObject root;
    private TextMeshProUGUI titleText;
    private TextMeshProUGUI bodyText;
    private TextMeshProUGUI progressText;
    private Image picture;
    private RectTransform pictureFrame;
    private AspectRatioFitter pictureFitter;
    private readonly List<GameObject> highlights = new List<GameObject>();
    private RectTransform buttonRow;
    private readonly List<Button> buttons = new List<Button>();
    private readonly List<Action> keyActions = new List<Action>();

    public static SessionFlowUI Instance
    {
        get
        {
            if (instance == null)
            {
                var go = new GameObject("SessionFlowUI");
                instance = go.AddComponent<SessionFlowUI>();
                instance.Build();
            }
            return instance;
        }
    }

    // ------------------------------------------------------------------ pantallas

    public void ShowMessage(string title, string body, string buttonLabel, Action onContinue)
    {
        Open();
        SetTexts(title, body, "");
        SetPicture(null);
        SetButtons(new[] { buttonLabel }, i => onContinue?.Invoke(), keyHints: false);
    }

    public void ShowQuestionnaire(QuestionnaireDefinition definition, Action<QuestionnaireResult> onDone)
    {
        var result = new QuestionnaireResult { form = definition != null ? definition.form : "Pretest" };

        if (definition == null || !definition.IsValid)
        {
            onDone?.Invoke(result);
            return;
        }

        ShowMessage(definition.title, definition.instructions + "\n\nUsa el mouse o las teclas 1 (Legítimo) y 2 (Phishing).",
            "Comenzar", () => ShowQuestionnaireItem(definition, 0, result, onDone));
    }

    private void ShowQuestionnaireItem(QuestionnaireDefinition def, int index, QuestionnaireResult result, Action<QuestionnaireResult> onDone)
    {
        if (index >= def.items.Length)
        {
            onDone?.Invoke(result);
            return;
        }

        QuestionnaireDefinition.Item item = def.items[index];
        float shownAt = Time.realtimeSinceStartup;

        Open();
        SetTexts(def.title, "¿Este correo es legítimo o es phishing?", $"Correo {index + 1} de {def.items.Length}");
        SetPicture(item.image);
        SetButtons(new[] { "Legítimo", "Phishing" }, choice =>
        {
            bool answeredPhishing = choice == 1;
            result.answers.Add(new QuestionnaireAnswer
            {
                id = item.id,
                signal = item.signal,
                isPhishing = item.isPhishing,
                answeredPhishing = answeredPhishing,
                correct = answeredPhishing == item.isPhishing,
                seconds = Time.realtimeSinceStartup - shownAt
            });
            ShowQuestionnaireItem(def, index + 1, result, onDone);
        });
    }

    public void ShowSus(Action<int[]> onDone)
    {
        var answers = new int[QuestionnaireScoring.SusItemCount];
        ShowMessage("Tu opinión sobre el juego",
            "Lee cada frase e indica qué tan de acuerdo estás, del 1 (totalmente en desacuerdo) al 5 (totalmente de acuerdo).\n" +
            "Puedes usar el mouse o las teclas 1 a 5.",
            "Comenzar", () => ShowSusItem(0, answers, onDone));
    }

    private void ShowSusItem(int index, int[] answers, Action<int[]> onDone)
    {
        if (index >= answers.Length)
        {
            onDone?.Invoke(answers);
            return;
        }

        Open();
        SetTexts("Tu opinión sobre el juego", SusStatements[index] +
            "\n\n<size=70%>1 = totalmente en desacuerdo · 5 = totalmente de acuerdo</size>",
            $"Frase {index + 1} de {answers.Length}");
        SetPicture(null);
        SetButtons(new[] { "1", "2", "3", "4", "5" }, choice =>
        {
            answers[index] = choice + 1;
            ShowSusItem(index + 1, answers, onDone);
        }, keyHints: false);
    }

    /// <summary>Resumen final con «Guardar mi registro» / «No guardar».</summary>
    public void ShowFinal(string summary, Action<bool> onDecision)
    {
        Open();
        SetTexts("Resumen de tu sesión", summary,
            "Si guardas, tu nombre y tus resultados quedan solo en esta PC para el estudio. Si no, no se escribe nada.");
        SetPicture(null);
        SetButtons(new[] { "Guardar mi registro", "No guardar" }, choice => onDecision?.Invoke(choice == 0));
    }

    /// <summary>Un correo con recuadros sobre las zonas donde estaba la señal (repaso).</summary>
    public void ShowAnnotatedEmail(string title, string body, Sprite email, IList<Rect> zones,
        string progress, string buttonLabel, Action onContinue)
    {
        Open();
        SetTexts(title, body, progress);
        SetPicture(email, annotated: true);
        SetHighlights(zones);
        SetButtons(new[] { buttonLabel }, i => onContinue?.Invoke(), keyHints: false);
    }

    private void SetHighlights(IList<Rect> zones)
    {
        foreach (GameObject h in highlights)
            Destroy(h);
        highlights.Clear();

        if (zones == null || pictureFrame == null)
            return;

        foreach (Rect z in zones)
        {
            var go = new GameObject("Senal", typeof(RectTransform));
            go.transform.SetParent(pictureFrame, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = new Vector2(z.xMin, z.yMin);
            rect.anchorMax = new Vector2(z.xMax, z.yMax);
            rect.offsetMin = new Vector2(-6f, -4f);
            rect.offsetMax = new Vector2(6f, 4f);

            // Marco de 4 bordes (sin tapar el texto del correo).
            Color c = new Color(0.95f, 0.25f, 0.25f, 0.95f);
            AddEdge(rect, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -5), Vector2.zero, c);
            AddEdge(rect, new Vector2(0, 0), new Vector2(1, 0), Vector2.zero, new Vector2(0, 5), c);
            AddEdge(rect, new Vector2(0, 0), new Vector2(0, 1), Vector2.zero, new Vector2(5, 0), c);
            AddEdge(rect, new Vector2(1, 0), new Vector2(1, 1), new Vector2(-5, 0), Vector2.zero, c);
            highlights.Add(go);
        }
    }

    private static void AddEdge(RectTransform parent, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax, Color color)
    {
        var go = new GameObject("Borde", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var r = (RectTransform)go.transform;
        r.anchorMin = aMin; r.anchorMax = aMax; r.offsetMin = oMin; r.offsetMax = oMax;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
    }

    public void Close()
    {
        if (root != null)
            root.SetActive(false);
    }

    // ------------------------------------------------------------------ construcción

    private void Open()
    {
        if (root != null)
            root.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void SetTexts(string title, string body, string progress)
    {
        titleText.text = title;
        bodyText.text = body;
        progressText.text = progress;
    }

    private void SetPicture(Sprite sprite, bool annotated = false)
    {
        if (!annotated)
            SetHighlights(null);

        picture.sprite = sprite;
        pictureFrame.gameObject.SetActive(sprite != null);
        if (sprite != null)
            pictureFitter.aspectRatio = sprite.rect.width / Mathf.Max(1f, sprite.rect.height);

        var frameArea = (RectTransform)pictureFrame.parent;
        var bodyRect = (RectTransform)bodyText.transform;
        bodyText.fontSize = 32;

        if (sprite != null && annotated)
        {
            // Repaso: el correo arriba y la explicación debajo.
            frameArea.anchorMin = new Vector2(0.14f, 0.40f);
            frameArea.anchorMax = new Vector2(0.86f, 0.86f);
            bodyRect.anchorMin = new Vector2(0.08f, 0.18f);
            bodyRect.anchorMax = new Vector2(0.92f, 0.39f);
            bodyText.fontSize = 26;
        }
        else if (sprite != null)
        {
            // Cuestionario: la pregunta arriba y corta, el correo grande.
            frameArea.anchorMin = new Vector2(0.10f, 0.20f);
            frameArea.anchorMax = new Vector2(0.90f, 0.79f);
            bodyRect.anchorMin = new Vector2(0.08f, 0.80f);
            bodyRect.anchorMax = new Vector2(0.92f, 0.87f);
        }
        else
        {
            bodyRect.anchorMin = new Vector2(0.12f, 0.24f);
            bodyRect.anchorMax = new Vector2(0.88f, 0.84f);
        }
    }

    private void SetButtons(string[] labels, Action<int> onClick, bool keyHints = true)
    {
        foreach (Button b in buttons)
        {
            b.gameObject.SetActive(false); // sale del layout en este mismo frame
            Destroy(b.gameObject);
        }
        buttons.Clear();
        keyActions.Clear();

        for (int i = 0; i < labels.Length; i++)
        {
            int index = i;
            string label = keyHints ? $"{labels[i]}  <size=70%>({i + 1})</size>" : labels[i];
            Button button = CreateButton(label);
            bool fired = false;
            Action action = () =>
            {
                if (fired) return;
                fired = true;
                GameAudio.Play("ui_click", 0.7f);
                onClick?.Invoke(index);
            };
            button.onClick.AddListener(() => action());
            buttons.Add(button);
            keyActions.Add(action);
        }

        if (buttons.Count > 0 && EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);
    }

    private void Update()
    {
        if (!IsOpen || keyActions.Count == 0)
            return;

        Keyboard k = Keyboard.current;
        if (k == null)
            return;

        Key[] digits = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
        Key[] numpad = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };

        for (int i = 0; i < keyActions.Count && i < digits.Length; i++)
        {
            if (k[digits[i]].wasPressedThisFrame || k[numpad[i]].wasPressedThisFrame)
            {
                keyActions[i]();
                return;
            }
        }

        // Con un solo botón, Enter también continúa.
        if (keyActions.Count == 1 && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame))
            keyActions[0]();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && IsOpen)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private void Build()
    {
        var canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 60;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        gameObject.AddComponent<GraphicRaycaster>();

        root = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        root.transform.SetParent(transform, false);
        Stretch((RectTransform)root.transform, Vector2.zero, Vector2.one);
        root.GetComponent<Image>().color = new Color(0.06f, 0.07f, 0.16f, 0.96f);

        titleText = CreateText("Titulo", new Vector2(0.06f, 0.88f), new Vector2(0.94f, 0.96f), 46, FontStyles.Bold);
        progressText = CreateText("Progreso", new Vector2(0.06f, 0.025f), new Vector2(0.94f, 0.07f), 22, FontStyles.Normal);
        progressText.color = new Color(1f, 1f, 1f, 0.65f);
        bodyText = CreateText("Cuerpo", new Vector2(0.12f, 0.24f), new Vector2(0.88f, 0.84f), 32, FontStyles.Normal);

        // Área del correo → marco con la proporción exacta de la imagen → imagen y recuadros dentro.
        var areaGo = new GameObject("AreaCorreo", typeof(RectTransform));
        areaGo.transform.SetParent(root.transform, false);
        Stretch((RectTransform)areaGo.transform, new Vector2(0.10f, 0.20f), new Vector2(0.90f, 0.79f));

        var frameGo = new GameObject("MarcoCorreo", typeof(RectTransform), typeof(AspectRatioFitter));
        frameGo.transform.SetParent(areaGo.transform, false);
        pictureFrame = (RectTransform)frameGo.transform;
        pictureFitter = frameGo.GetComponent<AspectRatioFitter>();
        pictureFitter.aspectMode = AspectRatioFitter.AspectMode.FitInParent;
        pictureFitter.aspectRatio = 2f;

        var picGo = new GameObject("Correo", typeof(RectTransform), typeof(Image));
        picGo.transform.SetParent(pictureFrame, false);
        Stretch((RectTransform)picGo.transform, Vector2.zero, Vector2.one);
        picture = picGo.GetComponent<Image>();
        picture.raycastTarget = false;

        var rowGo = new GameObject("Botones", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        rowGo.transform.SetParent(root.transform, false);
        buttonRow = (RectTransform)rowGo.transform;
        Stretch(buttonRow, new Vector2(0.15f, 0.08f), new Vector2(0.85f, 0.17f));
        var layout = rowGo.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 28;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = layout.childForceExpandHeight = true;

        root.SetActive(false);
    }

    private TextMeshProUGUI CreateText(string name, Vector2 min, Vector2 max, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(root.transform, false);
        Stretch((RectTransform)go.transform, min, max);
        var t = go.GetComponent<TextMeshProUGUI>();
        t.fontSize = size;
        t.fontStyle = style;
        t.alignment = TextAlignmentOptions.Center;
        t.color = Color.white;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    private Button CreateButton(string label)
    {
        var go = new GameObject("Boton", typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(buttonRow, false);
        var image = go.GetComponent<Image>();
        image.color = new Color(0.96f, 0.72f, 0.25f);
        var button = go.GetComponent<Button>();
        var colors = button.colors;
        colors.highlightedColor = new Color(1f, 0.85f, 0.5f);
        colors.pressedColor = new Color(0.8f, 0.58f, 0.18f);
        button.colors = colors;

        var textGo = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        textGo.transform.SetParent(go.transform, false);
        Stretch((RectTransform)textGo.transform, Vector2.zero, Vector2.one);
        var text = textGo.GetComponent<TextMeshProUGUI>();
        text.text = label;
        text.fontSize = 32;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.12f, 0.11f, 0.3f);
        text.raycastTarget = false;
        return button;
    }

    private static void Stretch(RectTransform rect, Vector2 min, Vector2 max)
    {
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}
