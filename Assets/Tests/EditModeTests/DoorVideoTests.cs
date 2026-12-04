using NUnit.Framework;
using UnityEngine;

/// <summary>Video de respuesta dentro de la puerta: la hoja se abre hacia atrás, la caja negra y los materiales.</summary>
public class DoorVideoTests
{
    private GameObject root;

    [TearDown]
    public void TearDown()
    {
        if (root != null) Object.DestroyImmediate(root);
    }

    private DoorOption MakeDoor()
    {
        // Marco con una hoja hija con bisagra a la derecha (como Doorway_Standard_low).
        root = new GameObject("Marco");
        var leafGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        leafGo.name = "Hoja";
        Object.DestroyImmediate(leafGo.GetComponent<Collider>());
        leafGo.transform.SetParent(root.transform, false);
        leafGo.transform.localPosition = new Vector3(0.54f, 0f, 0f);
        // Desplaza la malla para que la bisagra quede en el borde: usamos un hijo intermedio de escala.
        var mesh = Object.Instantiate(leafGo.GetComponent<MeshFilter>().sharedMesh);
        var verts = mesh.vertices;
        for (int i = 0; i < verts.Length; i++)
            verts[i] = new Vector3(verts[i].x * 1.08f - 0.55f, verts[i].y * 2.12f + 1.07f, verts[i].z * 0.18f);
        mesh.vertices = verts;
        mesh.RecalculateBounds();
        leafGo.GetComponent<MeshFilter>().sharedMesh = mesh;
        return root.AddComponent<DoorOption>();
    }

    [Test]
    public void Door_FindsLeafAndOpening()
    {
        DoorOption door = MakeDoor();
        Assert.IsNotNull(door.Leaf);
        Rect op = door.OpeningLocal;
        Assert.AreEqual(-0.55f, op.xMin, 0.02f);
        Assert.AreEqual(0.53f, op.xMax, 0.02f);
        Assert.AreEqual(2.13f, op.yMax, 0.02f);
    }

    [Test]
    public void Door_OpensAwayFromPlayer()
    {
        DoorOption door = MakeDoor();
        Quaternion open = FeedbackVideo.OpenRotation(door);
        Vector3 center = open * door.LeafMeshCenter;
        Assert.Less(center.z, -0.3f, "La hoja debe abrirse hacia la oscuridad (z local negativa), no hacia el jugador.");
    }

    [Test]
    public void Door_InitializeClosesLeaf()
    {
        DoorOption door = MakeDoor();
        door.Leaf.localRotation = FeedbackVideo.OpenRotation(door);
        door.Initialize(DoorType.VerySafe, true, null, null);
        Assert.AreEqual(0f, Quaternion.Angle(door.Leaf.localRotation, door.LeafClosedRotation), 0.01f);
    }

    [Test]
    public void Materials_AreInResources()
    {
        var video = Resources.Load<Material>(FeedbackVideo.VideoMaterialPath);
        var maskMat = Resources.Load<Material>(FeedbackVideo.MaskMaterialPath);
        Assert.IsNotNull(video);
        Assert.IsNotNull(maskMat);
        Assert.AreEqual("TecsupVerse/PortalMask", maskMat.shader.name);
        Assert.AreEqual("TecsupVerse/VideoLumaKey", video.shader.name);
    }

    [Test]
    public void Door_CanBeChosenOnlyFromTheFront()
    {
        var go = new GameObject("Puerta");
        root = go;
        go.transform.rotation = Quaternion.Euler(0f, 90f, 0f); // mira a +x, como en la sala
        Assert.IsTrue(DoorOption.IsInFront(go.transform, new Vector3(10f, 2f, 0f)), "de frente");
        Assert.IsTrue(DoorOption.IsInFront(go.transform, new Vector3(10f, 2f, 20f)), "en diagonal (63°)");
        Assert.IsFalse(DoorOption.IsInFront(go.transform, new Vector3(-3f, 2f, 0f)), "desde atrás");
        Assert.IsFalse(DoorOption.IsInFront(go.transform, new Vector3(1f, 2f, 10f)), "casi de costado");
    }

    [Test]
    public void ClipPlane_KeepsTheFrontAndCutsBehindTheDarkness()
    {
        DoorOption door = MakeDoor();
        door.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
        Vector4 p = FeedbackVideo.ClipPlaneFor(door);
        System.Func<Vector3, float> side = w => p.x * w.x + p.y * w.y + p.z * w.z + p.w;
        Assert.Greater(side(door.transform.TransformPoint(new Vector3(0f, 1f, 0.5f))), 0f, "delante se ve");
        Assert.Less(side(door.transform.TransformPoint(new Vector3(0f, 1f, -0.5f))), 0f, "detrás se recorta");
        var leafMat = Resources.Load<Material>(FeedbackVideo.LeafMaterialPath);
        Assert.IsNotNull(leafMat);
        Assert.AreEqual("TecsupVerse/LitPortalClip", leafMat.shader.name);
    }

    [Test]
    public void MaskSitsBehindClosedLeaf()
    {
        Assert.Less(FeedbackVideo.MaskDepth, -0.09f, "detrás de la hoja cerrada (grosor ±0,09)");
        Assert.Greater(FeedbackVideo.MaskDepth, -0.21f, "dentro del grosor del marco");
    }

    [Test]
    public void WrongFraming_ScalesUpToMatchCorrectStart()
    {
        Assert.Greater(FeedbackVideo.WrongFraming.x, 1f);
        Assert.AreEqual(FeedbackVideo.WrongFraming.x, FeedbackVideo.WrongFraming.y, 1e-4f);
        Assert.AreEqual(1f, FeedbackVideo.CorrectFraming.x, 1e-4f);
    }
}
