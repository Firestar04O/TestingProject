using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Construye el banco de evidencias del minijuego a partir de Assets/Evidencias/evidencias.json
/// y de las imágenes en Assets/Evidencias/Imagenes:
///   1. Configura cada imagen como Sprite.
///   2. Crea o actualiza un EvidenceData por correo (Assets/Evidencias/Datos).
///   3. Crea o actualiza un LevelDefinition por nivel (Assets/Evidencias/Niveles).
///   4. Asigna los niveles al VerificationManager de la escena abierta y la guarda.
/// Para agregar correos: añadir la imagen y su entrada en el JSON, y volver a ejecutar el menú.
/// </summary>
public static class EvidenceBankBuilder
{
    public const string Root = "Assets/Evidencias";
    public const string ImagesDir = Root + "/Imagenes";
    public const string DataDir = Root + "/Datos";
    public const string LevelsDir = Root + "/Niveles";
    public const string ManifestPath = Root + "/evidencias.json";

    [Serializable]
    private class Entry
    {
        public string id;
        public int level;
        public string type;
        public string theme;
        public string subject;
        public string[] signals;
        public string explanation;
    }

    [Serializable]
    private class Manifest
    {
        public Entry[] evidences;
    }

    // Composición de puertas por nivel (siempre una segura). La dificultad crece con las dudosas.
    private static readonly DoorType[][] Composition =
    {
        new[] { DoorType.VerySafe, DoorType.VeryFake, DoorType.VeryFake },
        new[] { DoorType.VerySafe, DoorType.Intermediate, DoorType.VeryFake },
        new[] { DoorType.VerySafe, DoorType.Intermediate, DoorType.VeryFake },
        new[] { DoorType.VerySafe, DoorType.Intermediate, DoorType.Intermediate },
    };

    private static readonly string[] Goals =
    {
        "Reconocer un dominio de remitente falso o parecido al oficial.",
        "Reconocer la urgencia o la amenaza como forma de presión.",
        "Reconocer premios inesperados y pedidos de credenciales o datos personales.",
        "Reconocer señales sutiles: enlaces engañosos, «Responder a» distinto y dominios con una letra cambiada.",
    };

    [MenuItem("TecsupVerse/Construir banco de evidencias")]
    public static void BuildFromMenu()
    {
        LevelDefinition[] levels = Build(assignToOpenScene: true);
        EditorUtility.DisplayDialog("Banco de evidencias",
            $"Se construyeron {levels.Length} niveles. Revisa la consola para el detalle.", "OK");
    }

    public static LevelDefinition[] Build(bool assignToOpenScene)
    {
        if (!File.Exists(ManifestPath))
        {
            Debug.LogError($"[TecsupVerse][Evidencias] No se encontró {ManifestPath}.");
            return new LevelDefinition[0];
        }

        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
        EnsureFolder(DataDir);
        EnsureFolder(LevelsDir);

        var byLevel = new SortedDictionary<int, List<EvidenceData>>();
        int created = 0;

        foreach (Entry entry in manifest.evidences)
        {
            string imagePath = $"{ImagesDir}/{entry.id}.png";
            ConfigureAsSprite(imagePath);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath);

            if (sprite == null)
            {
                Debug.LogError($"[TecsupVerse][Evidencias] Falta la imagen {imagePath}.");
                continue;
            }

            string dataPath = $"{DataDir}/{entry.id}.asset";
            var data = AssetDatabase.LoadAssetAtPath<EvidenceData>(dataPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<EvidenceData>();
                AssetDatabase.CreateAsset(data, dataPath);
                created++;
            }

            data.image = sprite;
            data.type = (DoorType)Enum.Parse(typeof(DoorType), entry.type);
            data.theme = entry.theme;
            data.subject = entry.subject;
            data.signals = entry.signals ?? new string[0];
            data.explanation = entry.explanation;
            EditorUtility.SetDirty(data);

            if (!byLevel.TryGetValue(entry.level, out List<EvidenceData> list))
                byLevel[entry.level] = list = new List<EvidenceData>();
            list.Add(data);
        }

        var levels = new List<LevelDefinition>();
        foreach (KeyValuePair<int, List<EvidenceData>> pair in byLevel)
        {
            int level = pair.Key;
            string levelPath = $"{LevelsDir}/Nivel{level}.asset";
            var definition = AssetDatabase.LoadAssetAtPath<LevelDefinition>(levelPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<LevelDefinition>();
                AssetDatabase.CreateAsset(definition, levelPath);
            }

            List<EvidenceData> evidences = pair.Value;
            definition.config = new LevelConfig
            {
                levelNumber = level,
                theme = new DoorTheme
                {
                    themeName = evidences[0].theme,
                    evidences = evidences.ToArray(),
                    verySafeSprites = SpritesOf(evidences, DoorType.VerySafe),
                    intermediateSprites = SpritesOf(evidences, DoorType.Intermediate),
                    veryFakeSprites = SpritesOf(evidences, DoorType.VeryFake),
                },
                doorTypes = (DoorType[])Composition[Mathf.Clamp(level - 1, 0, Composition.Length - 1)].Clone(),
                correctDoorType = DoorType.VerySafe,
            };
            definition.learningGoal = Goals[Mathf.Clamp(level - 1, 0, Goals.Length - 1)];
            EditorUtility.SetDirty(definition);
            levels.Add(definition);
        }

        AssetDatabase.SaveAssets();

        if (assignToOpenScene)
            AssignToOpenScene(levels.ToArray());

        Debug.Log($"[TecsupVerse][Evidencias] {manifest.evidences.Length} evidencias ({created} nuevas) en {levels.Count} niveles.");
        return levels.ToArray();
    }

    private static void AssignToOpenScene(LevelDefinition[] levels)
    {
        var manager = UnityEngine.Object.FindFirstObjectByType<VerificationManager>(FindObjectsInactive.Include);
        if (manager == null)
        {
            Debug.LogWarning("[TecsupVerse][Evidencias] No hay VerificationManager en la escena abierta; abre TesisProject y vuelve a ejecutar.");
            return;
        }

        var serialized = new SerializedObject(manager);
        SerializedProperty property = serialized.FindProperty("levelAssets");
        property.arraySize = levels.Length;
        for (int i = 0; i < levels.Length; i++)
            property.GetArrayElementAtIndex(i).objectReferenceValue = levels[i];
        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(manager.gameObject.scene);
        EditorSceneManager.SaveScene(manager.gameObject.scene);
        Debug.Log($"[TecsupVerse][Evidencias] Niveles asignados a {manager.name} en {manager.gameObject.scene.name}.");
    }

    private static Sprite[] SpritesOf(List<EvidenceData> evidences, DoorType type)
    {
        var sprites = new List<Sprite>();
        foreach (EvidenceData evidence in evidences)
            if (evidence.type == type && evidence.image != null)
                sprites.Add(evidence.image);
        return sprites.ToArray();
    }

    private static void ConfigureAsSprite(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            return;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.maxTextureSize != 2048) { importer.maxTextureSize = 2048; changed = true; }

        if (changed)
            importer.SaveAndReimport();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent))
            EnsureFolder(parent);

        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
