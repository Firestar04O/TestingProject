using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Video;

/// <summary>
/// Respuesta al elegir una puerta, dentro del mundo: la puerta elegida se abre hacia una oscuridad y
/// de ella sale el cartero (acierto) o el cartero se transforma en ladrón (error). El video tiene fondo
/// negro, que el shader «TecsupVerse/VideoLumaKey» vuelve transparente; el cuadro gira para mirar
/// siempre al jugador (no se ve plano de lado) y la cámara se orienta suave hacia la puerta; ya abierta,
/// el jugador puede moverse y mirar (no elegir ni escanear) hasta que termina. La oscuridad es un plano
/// detrás de la hoja (shader «TecsupVerse/PortalMask») que tapa el piso y la pared de detrás.
/// Se puede saltar con clic, E, Espacio o Enter; el sonido sigue el volumen de efectos y se puede
/// desactivar en Ajustes («Permitir video de respuesta»).
///
/// Los videos van en Assets/Resources/Videos (H.264 + AAC, ya recortados). Se crea solo en ejecución.
/// </summary>
public class FeedbackVideo : MonoBehaviour
{
    public const string CorrectClip = "Videos/CarteroAciertoXd";
    public const string WrongClip = "Videos/CorreoErrorXd";
    public const string VideoMaterialPath = "Videos/M_VideoLumaKey";
    public const string MaskMaterialPath = "Videos/M_MascaraPuerta";
    public const string LeafMaterialPath = "Videos/M_HojaPortal";

    /// <summary>Segundos mínimos antes de poder saltar (evita saltarlo con el mismo clic que eligió la puerta).</summary>
    public const float SkipAfter = 0.6f;

    public const float OpenSeconds = 0.55f;
    public const float CloseSeconds = 0.4f;
    public const float OpenAngle = 85f;

    // Encuadre por clip (escala xy, desplazamiento zw en UV) para que el cartero empiece igual en ambos
    // videos; medido sobre el primer cuadro (acierto: 799 px de alto; error: 763 px).
    public static readonly Vector4 CorrectFraming = new Vector4(1f, 1f, 0f, 0f);
    public static readonly Vector4 WrongFraming = new Vector4(1.047f, 1.047f, 0.0096f, 0.0072f);

    // Medidas en el espacio local de la puerta (el prefab está a escala 5).
    public const float QuadHeight = 3.0f;      // el cartero queda más o menos de la altura del jugador
    public const float FeetV = 0.166f;         // altura de los pies dentro del video (desde abajo)
    public const float QuadDepth = -0.5f;
    public const float MaskDepth = -0.11f;     // justo detrás de la hoja cerrada: al abrirse, la hoja se hunde en la oscuridad

    private static FeedbackVideo instance;

    public static bool IsPlaying => instance != null && instance.playing;

    private VideoPlayer player;
    private AudioSource audioSource;
    private RenderTexture target;
    private bool playing;

    private GameObject mask;
    private Renderer leafRenderer;
    private Material[] leafOriginal;
    private Material[] leafClip;
    private GameObject quad;
    private Material videoMat;

    /// <summary>¿El video de error corresponde a esta señal? (Se conserva por compatibilidad.)</summary>
    public static bool WrongVideoMatches(string[] signals)
    {
        if (signals == null)
            return false;
        foreach (string s in signals)
            if (!string.IsNullOrEmpty(s) && s.IndexOf("dominio", StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        return false;
    }

    /// <summary>Abre la puerta, reproduce el video dentro y espera a que termine (o lo salten). Sin video, no espera.</summary>
    public static IEnumerator Play(bool correct, DoorOption door = null)
    {
        if (!GameSettings.AllowFeedbackVideo)
            yield break;

        VideoClip clip = Resources.Load<VideoClip>(correct ? CorrectClip : WrongClip);
        if (clip == null)
        {
            GameLog.Warn("FeedbackVideo", "No se encontró el video en Resources/" + (correct ? CorrectClip : WrongClip));
            yield break;
        }

        // Nunca dos a la vez (comparten reproductor y cámara).
        while (IsPlaying)
            yield return null;

        yield return Ensure().PlayRoutine(clip, correct ? CorrectFraming : WrongFraming, door);
    }

    private static FeedbackVideo Ensure()
    {
        if (instance == null)
        {
            var go = new GameObject("FeedbackVideo");
            instance = go.AddComponent<FeedbackVideo>();
            instance.Build();
        }
        return instance;
    }

    private void Build()
    {
        audioSource = gameObject.AddComponent<AudioSource>();
        audioSource.playOnAwake = false;
        audioSource.spatialBlend = 0f;

        player = gameObject.AddComponent<VideoPlayer>();
        player.playOnAwake = false;
        player.isLooping = false;
        player.renderMode = VideoRenderMode.RenderTexture;
        player.audioOutputMode = VideoAudioOutputMode.AudioSource;
        player.SetTargetAudioSource(0, audioSource);
        player.timeUpdateMode = VideoTimeUpdateMode.UnscaledGameTime;
    }

    private IEnumerator PlayRoutine(VideoClip clip, Vector4 framing, DoorOption door)
    {
        playing = true;

        if (target == null || target.width != (int)clip.width || target.height != (int)clip.height)
        {
            if (target != null) target.Release();
            target = new RenderTexture((int)Mathf.Max(16, clip.width), (int)Mathf.Max(16, clip.height), 0);
        }
        player.targetTexture = target;
        player.clip = clip;
        player.EnableAudioTrack(0, true);
        audioSource.volume = GameAudio.MasterVolume * GameAudio.SfxVolume;
        player.Prepare();
        float waitPrepare = 0f;
        while (!player.isPrepared && waitPrepare < 3f)
        {
            waitPrepare += Time.unscaledDeltaTime;
            yield return null;
        }

        Freeze(true);
        if (EvidenceViewerUI.IsVisible)
            EvidenceViewerUI.Hide();

        bool inWorld = door != null && BuildStage(door, clip, framing);

        Transform leaf = inWorld ? door.Leaf : null;
        Quaternion leafClosed = leaf != null ? door.LeafClosedRotation : Quaternion.identity;
        Quaternion leafOpen = leaf != null ? OpenRotation(door) : Quaternion.identity;

        // La cámara se orienta hacia la puerta mientras se abre.
        PlayerLook look = FindFirstObjectByType<PlayerLook>();
        bool aim = inWorld && look != null && Camera.main != null;
        float startYaw = 0f, startPitch = 0f, targetYaw = 0f, targetPitch = 0f;
        if (aim)
        {
            startYaw = look.transform.eulerAngles.y;
            startPitch = look.Pitch;
            Rect op = door.OpeningLocal;
            Vector3 focus = door.transform.TransformPoint(new Vector3(op.center.x, op.yMax * 0.5f, QuadDepth));
            Vector3 camPos = Camera.main.transform.position;
            Vector3 flat = focus - camPos;
            flat.y = 0f;
            targetYaw = flat.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flat).eulerAngles.y : startYaw;
            targetPitch = Mathf.Clamp(Mathf.Atan2(camPos.y - focus.y, Mathf.Max(0.1f, flat.magnitude)) * Mathf.Rad2Deg, -30f, 30f);
        }

        if (!inWorld)
            EvidenceViewerUI.ShowVideo(target, clip.width / Mathf.Max(1f, (float)clip.height));

        player.Play();
        float duration = (float)clip.length;
        float t = 0f;
        bool skipped = false;
        bool released = false;
        while (t < duration && !skipped)
        {
            if (PauseMenuUI.IsOpen || GamePause.IsPaused)
            {
                if (player.isPlaying) player.Pause();
                yield return null;
                continue;
            }
            if (!player.isPlaying) player.Play();

            t += Time.unscaledDeltaTime;
            float alpha = Mathf.Clamp01((t - 0.15f) / 0.3f) * Mathf.Clamp01((duration - t) / 0.25f);
            audioSource.volume = GameAudio.MasterVolume * GameAudio.SfxVolume * Mathf.Clamp01((duration - t) / 0.25f);

            if (inWorld)
            {
                float k = Smooth(t / OpenSeconds);
                if (leaf != null) leaf.localRotation = Quaternion.Slerp(leafClosed, leafOpen, k);
                if (aim && !released) look.SetYawPitch(Mathf.LerpAngle(startYaw, targetYaw, k), Mathf.Lerp(startPitch, targetPitch, k));
                // Abierta la puerta, el jugador puede moverse y mirar para verla desde otro ángulo
                // (sin elegir ni escanear: eso vuelve al terminar).
                if (!released && t >= OpenSeconds)
                {
                    released = true;
                    SetFreeToWatch(true);
                }
                if (videoMat != null) videoMat.SetFloat("_Fade", alpha);
                Billboard();
            }
            else
            {
                EvidenceViewerUI.SetVideoAlpha(alpha);
            }

            if (t > SkipAfter && SkipPressed())
                skipped = true;
            yield return null;
        }

        player.Stop();
        if (inWorld)
        {
            if (quad != null) quad.SetActive(false);
            if (leaf != null)
            {
                Quaternion from = leaf.localRotation;
                for (float c = 0f; c < CloseSeconds; c += Time.unscaledDeltaTime)
                {
                    leaf.localRotation = Quaternion.Slerp(from, leafClosed, Smooth(c / CloseSeconds));
                    yield return null;
                }
                leaf.localRotation = leafClosed;
            }
            TearDownStage();
        }
        else
        {
            EvidenceViewerUI.HideVideo();
        }

        playing = false;
        Freeze(false);
    }

    private static float Smooth(float x)
    {
        x = Mathf.Clamp01(x);
        return x * x * (3f - 2f * x);
    }

    // ---------------------------------------------------------------- escenario dentro de la puerta

    /// <summary>Rotación abierta de la hoja: gira hacia el lado contrario al jugador (z local negativa del marco).</summary>
    public static Quaternion OpenRotation(DoorOption door)
    {
        Quaternion closed = door.LeafClosedRotation;
        Vector3 c = door.LeafMeshCenter;
        Quaternion a = closed * Quaternion.Euler(0f, OpenAngle, 0f);
        Quaternion b = closed * Quaternion.Euler(0f, -OpenAngle, 0f);
        return (a * c).z < (b * c).z ? a : b;
    }

    private bool BuildStage(DoorOption door, VideoClip clip, Vector4 framing)
    {
        Rect op = door.OpeningLocal;
        if (op.width <= 0f || op.height <= 0f)
            return false;

        Material baseVideo = Resources.Load<Material>(VideoMaterialPath);
        Material maskMat = Resources.Load<Material>(MaskMaterialPath);
        if (baseVideo == null || maskMat == null)
        {
            GameLog.Warn("FeedbackVideo", "Faltan los materiales del video en la puerta (Resources/Videos).");
            return false;
        }

        // Oscuridad en el hueco: un plano que tapa lo que hay detrás (piso, pared) y marca dónde puede
        // dibujarse el video (stencil), así nada asoma por detrás del marco si se mira de lado.
        // Mira hacia el jugador (z local positiva); desde atrás no se ve.
        mask = GameObject.CreatePrimitive(PrimitiveType.Quad);
        mask.name = "MascaraPuerta";
        Destroy(mask.GetComponent<Collider>());
        mask.transform.SetParent(door.transform, false);
        mask.transform.localPosition = new Vector3(op.center.x, op.center.y, MaskDepth);
        mask.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        mask.transform.localScale = new Vector3(op.width + 0.02f, op.height + 0.02f, 1f);
        var mkr = mask.GetComponent<MeshRenderer>();
        mkr.sharedMaterial = maskMat;
        mkr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mkr.receiveShadows = false;

        // La hoja se recorta al cruzar el plano oscuro: desaparece como por un portal.
        ClipLeaf(door);

        // Cuadro del video: los pies del cartero sobre el piso de la caja.
        quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "VideoPuerta";
        Destroy(quad.GetComponent<Collider>());
        float h = QuadHeight;
        float w = h * clip.width / Mathf.Max(1f, (float)clip.height);
        quad.transform.SetParent(door.transform, false);
        quad.transform.localScale = new Vector3(w, h, 1f);
        quad.transform.localPosition = new Vector3(op.center.x, h * 0.5f - FeetV * h, QuadDepth);
        videoMat = new Material(baseVideo);
        videoMat.SetTexture("_MainTex", target);
        videoMat.SetVector("_UVScaleOffset", framing);
        videoMat.SetFloat("_Fade", 0f);
        var qr = quad.GetComponent<MeshRenderer>();
        qr.sharedMaterial = videoMat;
        qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        qr.receiveShadows = false;
        Billboard();
        return true;
    }

    /// <summary>Plano de corte en el mundo (normal hacia el jugador, a la altura de la oscuridad).</summary>
    public static Vector4 ClipPlaneFor(DoorOption door)
    {
        Vector3 n = door.transform.TransformDirection(Vector3.forward).normalized;
        Vector3 p = door.transform.TransformPoint(new Vector3(0f, 0f, MaskDepth));
        return new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, p));
    }

    private void ClipLeaf(DoorOption door)
    {
        Material baseClip = Resources.Load<Material>(LeafMaterialPath);
        Transform leaf = door.Leaf;
        if (baseClip == null || leaf == null)
            return;
        leafRenderer = leaf.GetComponent<Renderer>();
        if (leafRenderer == null)
            return;
        leafOriginal = leafRenderer.sharedMaterials;
        leafClip = new Material[leafOriginal.Length];
        Vector4 plane = ClipPlaneFor(door);
        for (int i = 0; i < leafOriginal.Length; i++)
        {
            Material src = leafOriginal[i];
            var m = new Material(baseClip);
            if (src != null)
            {
                if (src.HasProperty("_BaseColor")) m.SetColor("_BaseColor", src.GetColor("_BaseColor"));
                if (src.HasProperty("_BaseMap") && src.GetTexture("_BaseMap") != null) m.SetTexture("_BaseMap", src.GetTexture("_BaseMap"));
                if (src.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
                if (src.HasProperty("_Metallic")) m.SetFloat("_Metallic", src.GetFloat("_Metallic"));
            }
            m.SetVector("_ClipPlane", plane);
            leafClip[i] = m;
        }
        leafRenderer.sharedMaterials = leafClip;
    }

    private void RestoreLeaf()
    {
        if (leafRenderer != null && leafOriginal != null)
            leafRenderer.sharedMaterials = leafOriginal;
        if (leafClip != null)
            foreach (Material m in leafClip)
                if (m != null) Destroy(m);
        leafRenderer = null;
        leafOriginal = null;
        leafClip = null;
    }

    /// <summary>El cuadro gira solo en vertical para mirar a la cámara.</summary>
    private void Billboard()
    {
        if (quad == null || Camera.main == null)
            return;
        Vector3 d = quad.transform.position - Camera.main.transform.position;
        d.y = 0f;
        if (d.sqrMagnitude > 0.0001f)
            quad.transform.rotation = Quaternion.LookRotation(d, Vector3.up);
    }

    private void TearDownStage()
    {
        if (quad != null) Destroy(quad);
        if (mask != null) Destroy(mask);
        RestoreLeaf();
        if (videoMat != null) Destroy(videoMat);
        quad = null;
        mask = null;
        videoMat = null;
    }

    // ---------------------------------------------------------------- utilidades

    /// <summary>Movimiento y vista libres mientras corre el video; interacción y escáner siguen apagados.</summary>
    private static void SetFreeToWatch(bool free)
    {
        var controller = FindFirstObjectByType<PlayerController>();
        var look = FindFirstObjectByType<PlayerLook>();
        if (controller != null)
            controller.EnableMovement(free);
        if (look != null)
            look.EnableLook(free);
    }

    // Jugador quieto mientras se abre la puerta, sin soltar el cursor (sigue siendo parte del juego).
    private static void Freeze(bool frozen)
    {
        var controller = FindFirstObjectByType<PlayerController>();
        var look = FindFirstObjectByType<PlayerLook>();
        if (controller != null)
        {
            controller.EnableMovement(!frozen);
            controller.EnableInteraction(!frozen);
            controller.EnableScanner(!frozen);
        }
        if (look != null)
            look.EnableLook(!frozen);
    }

    private static bool SkipPressed()
    {
        Keyboard k = Keyboard.current;
        Mouse m = Mouse.current;
        return (m != null && m.leftButton.wasPressedThisFrame)
            || (k != null && (k.eKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame
                || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame));
    }

    private void OnDestroy()
    {
        TearDownStage();
        if (target != null) target.Release();
        if (instance == this) instance = null;
    }
}
