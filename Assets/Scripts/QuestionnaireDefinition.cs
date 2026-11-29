using System;
using UnityEngine;

/// <summary>
/// Un cuestionario dentro del juego (pretest o postest): una lista de correos que el
/// participante clasifica como «Legítimo» o «Phishing». Se edita en el Inspector, sin tocar
/// código, para que el asesor pueda cambiar los correos o su orden.
///
/// Los assets se generan con TecsupVerse → Construir cuestionarios, a partir de
/// Assets/Cuestionarios/cuestionarios.json.
/// </summary>
[CreateAssetMenu(menuName = "TecsupVerse/Cuestionario", fileName = "Cuestionario")]
public class QuestionnaireDefinition : ScriptableObject
{
    [Serializable]
    public class Item
    {
        public string id;
        public Sprite image;
        public bool isPhishing;
        [Tooltip("Señal que contiene (vacío si es legítimo). Solo se usa para el análisis.")]
        public string signal;
    }

    [Tooltip("Pretest o Postest. Se guarda así en el registro.")]
    public string form = "Pretest";

    public string title = "Antes de empezar";

    [TextArea(2, 5)]
    public string instructions =
        "Vas a ver algunos correos. Para cada uno, indica si te parece legítimo o phishing. " +
        "No hay penalización: responde lo que harías en tu correo real.";

    public Item[] items = new Item[0];

    public bool IsValid
    {
        get
        {
            if (items == null || items.Length == 0)
                return false;
            foreach (Item item in items)
                if (item == null || item.image == null)
                    return false;
            return true;
        }
    }
}
