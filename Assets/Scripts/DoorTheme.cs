using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public class DoorTheme
{
    [Header("Theme")]
    public string themeName;

    [Header("Evidencias (recomendado)")]
    [Tooltip("Si hay evidencias asignadas, se usan en lugar de las listas de sprites de abajo.")]
    public EvidenceData[] evidences = new EvidenceData[0];

    [Header("Sprites (formato anterior)")]
    public Sprite[] verySafeSprites;
    public Sprite[] intermediateSprites;
    public Sprite[] veryFakeSprites;

    // Caché por tipo para no crear arreglos nuevos en cada nivel (ver optimización del Lab14).
    [System.NonSerialized]
    private Dictionary<DoorType, Sprite[]> spritesByTypeCache;

    public bool UsesEvidences => evidences != null && evidences.Length > 0;

    public Sprite GetRandomSprite(DoorType doorType)
    {
        Sprite[] selectedSprites = GetSpritesByType(doorType);

        if (selectedSprites == null || selectedSprites.Length == 0)
        {
            GameLog.Warn("Evidencias", $"El tema {themeName} no tiene evidencias para {doorType}.");
            return null;
        }

        int randomIndex = Random.Range(0, selectedSprites.Length);
        return selectedSprites[randomIndex];
    }

    public Sprite[] GetSpritesByType(DoorType doorType)
    {
        if (UsesEvidences)
        {
            if (spritesByTypeCache == null)
                spritesByTypeCache = new Dictionary<DoorType, Sprite[]>();

            if (!spritesByTypeCache.TryGetValue(doorType, out Sprite[] cached))
            {
                var list = new List<Sprite>();
                foreach (EvidenceData evidence in evidences)
                {
                    if (evidence != null && evidence.type == doorType && evidence.image != null)
                        list.Add(evidence.image);
                }

                cached = list.ToArray();
                spritesByTypeCache[doorType] = cached;
            }

            return cached;
        }

        switch (doorType)
        {
            case DoorType.VerySafe:
                return verySafeSprites;

            case DoorType.Intermediate:
                return intermediateSprites;

            case DoorType.VeryFake:
                return veryFakeSprites;

            default:
                return null;
        }
    }

    /// <summary>Devuelve la evidencia cuya imagen es <paramref name="sprite"/>, o null.</summary>
    public EvidenceData FindEvidence(Sprite sprite)
    {
        if (sprite == null || !UsesEvidences)
            return null;

        foreach (EvidenceData evidence in evidences)
        {
            if (evidence != null && evidence.image == sprite)
                return evidence;
        }

        return null;
    }

    /// <summary>Borra la caché; llamarla si se cambian las evidencias en tiempo de ejecución.</summary>
    public void InvalidateCache()
    {
        spritesByTypeCache?.Clear();
    }
}
