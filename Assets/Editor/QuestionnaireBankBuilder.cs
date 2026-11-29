using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Crea los assets del pretest y del postest dentro del juego a partir de
/// Assets/Cuestionarios/cuestionarios.json y de las imágenes de Assets/Cuestionarios/Imagenes.
/// Ambas formas son paralelas: las mismas cuatro señales, con correos distintos
/// y distintos de los que aparecen en los niveles.
/// </summary>
public static class QuestionnaireBankBuilder
{
    private const string Root = "Assets/Cuestionarios";
    private const string ManifestPath = Root + "/cuestionarios.json";
    private const string ImagesFolder = Root + "/Imagenes";

    // Orden de presentación (índices del manifiesto dentro de cada forma) para que
    // legítimos y phishing no se alternen de forma predecible.
    private static readonly int[] PretestOrder = { 0, 1, 3, 2, 5, 4, 7, 6 };
    private static readonly int[] PostestOrder = { 1, 0, 2, 3, 5, 4, 6, 7 };

    [Serializable] private class Manifest { public ManifestItem[] items; }
    [Serializable] private class ManifestItem { public string id; public string form; public bool isPhishing; public string signal; public string subject; }

    [MenuItem("TecsupVerse/Construir cuestionarios")]
    public static void BuildFromMenu()
    {
        var result = Build();
        Debug.Log($"[TecsupVerse][Cuestionarios] {result.Count} cuestionarios creados.");
    }

    public static List<QuestionnaireDefinition> Build()
    {
        var manifest = JsonUtility.FromJson<Manifest>(File.ReadAllText(ManifestPath));
        var created = new List<QuestionnaireDefinition>();

        foreach (string form in new[] { "Pretest", "Postest" })
        {
            ManifestItem[] formItems = manifest.items.Where(i => i.form == form).ToArray();
            int[] order = form == "Pretest" ? PretestOrder : PostestOrder;
            if (order.Length != formItems.Length)
                order = Enumerable.Range(0, formItems.Length).ToArray();

            var items = new List<QuestionnaireDefinition.Item>();
            foreach (int index in order)
            {
                ManifestItem m = formItems[index];
                string imagePath = $"{ImagesFolder}/{m.id}.png";
                ConfigureAsSprite(imagePath);
                items.Add(new QuestionnaireDefinition.Item
                {
                    id = m.id,
                    image = AssetDatabase.LoadAssetAtPath<Sprite>(imagePath),
                    isPhishing = m.isPhishing,
                    signal = m.signal
                });
            }

            string assetPath = $"{Root}/{form}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<QuestionnaireDefinition>(assetPath);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<QuestionnaireDefinition>();
                AssetDatabase.CreateAsset(asset, assetPath);
            }

            asset.form = form;
            asset.title = form == "Pretest" ? "Antes de empezar: ¿legítimo o phishing?" : "Para terminar: ¿legítimo o phishing?";
            asset.instructions = form == "Pretest"
                ? "Vas a ver 8 correos. Para cada uno, indica si te parece legítimo o phishing. No hay penalización: responde lo que harías en tu correo real."
                : "Ahora otros 8 correos, distintos de los del juego. Indica si cada uno es legítimo o phishing.";
            asset.items = items.ToArray();
            EditorUtility.SetDirty(asset);
            created.Add(asset);
        }

        AssetDatabase.SaveAssets();
        return created;
    }

    private static void ConfigureAsSprite(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            return;

        if (importer.textureType == TextureImporterType.Sprite && importer.maxTextureSize >= 2048 && !importer.mipmapEnabled)
            return;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.maxTextureSize = 2048;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SaveAndReimport();
    }
}
