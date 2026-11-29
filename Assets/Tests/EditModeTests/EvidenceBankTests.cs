using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

// Fase 1: banco de evidencias y niveles progresivos.
public class EvidenceBankTests
{
    private const string LevelsDir = "Assets/Evidencias/Niveles";

    private static LevelDefinition[] LoadLevels()
    {
        return AssetDatabase.FindAssets("t:LevelDefinition", new[] { LevelsDir })
            .Select(guid => AssetDatabase.LoadAssetAtPath<LevelDefinition>(AssetDatabase.GUIDToAssetPath(guid)))
            .Where(level => level != null)
            .OrderBy(level => level.config.levelNumber)
            .ToArray();
    }

    private static int Count(LevelDefinition level, DoorType type)
    {
        return level.config.doorTypes.Count(t => t == type);
    }

    [Test]
    public void Bank_HasFourLevels()
    {
        Assert.That(LoadLevels().Length, Is.EqualTo(4), "Deben existir 4 niveles en " + LevelsDir);
    }

    [Test]
    public void EveryLevel_IsSolvable_AndHasEnoughDistinctEvidences()
    {
        foreach (LevelDefinition level in LoadLevels())
        {
            Assert.That(DoorSpawner.IsLevelSolvable(level.config), Is.True, $"El nivel {level.name} no tiene puerta segura.");
            Assert.That(level.config.theme.UsesEvidences, Is.True, $"El nivel {level.name} no usa evidencias.");

            foreach (DoorType type in level.config.doorTypes.Distinct())
            {
                int needed = Count(level, type);
                int available = level.config.theme.GetSpritesByType(type).Length;
                Assert.That(available, Is.GreaterThanOrEqualTo(needed + (type == DoorType.VerySafe ? 1 : 0)),
                    $"El nivel {level.name} necesita más evidencias de tipo {type} para no repetirlas.");
            }
        }
    }

    [Test]
    public void EveryEvidence_HasImageExplanationAndCoherentSignals()
    {
        foreach (LevelDefinition level in LoadLevels())
        {
            foreach (EvidenceData evidence in level.config.theme.evidences)
            {
                Assert.That(evidence.IsValid, Is.True, $"{evidence.name} no tiene imagen o explicación.");

                if (evidence.type == DoorType.VerySafe)
                    Assert.That(evidence.signals, Is.Empty, $"{evidence.name} es segura y no debería tener señales.");
                else
                    Assert.That(evidence.signals, Is.Not.Empty, $"{evidence.name} debería indicar al menos una señal.");
            }
        }
    }

    [Test]
    public void Difficulty_NeverDecreases_AndThemesAreDistinct()
    {
        LevelDefinition[] levels = LoadLevels();

        for (int i = 1; i < levels.Length; i++)
        {
            Assert.That(Count(levels[i], DoorType.Intermediate),
                Is.GreaterThanOrEqualTo(Count(levels[i - 1], DoorType.Intermediate)),
                $"El nivel {i + 1} tiene menos opciones dudosas que el anterior.");
        }

        Assert.That(levels.Select(l => l.config.theme.themeName).Distinct().Count(), Is.EqualTo(levels.Length),
            "Cada nivel debe tener un tema distinto.");
        Assert.That(Count(levels.Last(), DoorType.VeryFake), Is.Zero, "El último nivel solo debe tener señales sutiles.");
    }

    [Test]
    public void DoorTheme_WithEvidences_FiltersSpritesByType_AndFindsEvidence()
    {
        var texture = new Texture2D(2, 2);
        Sprite safeSprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        Sprite fakeSprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);

        var safe = ScriptableObject.CreateInstance<EvidenceData>();
        safe.image = safeSprite; safe.type = DoorType.VerySafe; safe.explanation = "Seguro";
        var fake = ScriptableObject.CreateInstance<EvidenceData>();
        fake.image = fakeSprite; fake.type = DoorType.VeryFake; fake.explanation = "Falso";

        var theme = new DoorTheme { themeName = "Prueba", evidences = new[] { safe, fake } };

        Assert.That(theme.GetSpritesByType(DoorType.VerySafe), Is.EqualTo(new[] { safeSprite }));
        Assert.That(theme.GetSpritesByType(DoorType.Intermediate), Is.Empty);
        Assert.That(theme.FindEvidence(fakeSprite), Is.SameAs(fake));

        Object.DestroyImmediate(safe);
        Object.DestroyImmediate(fake);
        Object.DestroyImmediate(texture);
    }

    [Test]
    public void Feedback_UsesTheEvidenceExplanation()
    {
        var evidence = ScriptableObject.CreateInstance<EvidenceData>();
        evidence.type = DoorType.VeryFake;
        evidence.explanation = "Explicación desde el asset.";

        var door = new GameObject().AddComponent<DoorOption>();
        door.Initialize(DoorType.VeryFake, false, null, evidence);

        Assert.That(SecurityFeedbackCatalog.GetExplanation(door), Is.EqualTo("Explicación desde el asset."));

        Object.DestroyImmediate(door.gameObject);
        Object.DestroyImmediate(evidence);
    }
}
