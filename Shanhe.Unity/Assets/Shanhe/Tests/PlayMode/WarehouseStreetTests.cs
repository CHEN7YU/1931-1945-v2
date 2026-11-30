using System.Collections;
using NUnit.Framework;
using Shanhe.Prototype;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

public sealed class WarehouseStreetTests
{
    private WarehouseStreetStudy street;

    [UnitySetUp]
    public IEnumerator Load()
    {
        yield return SceneManager.LoadSceneAsync("WarehouseStreet");
        yield return null;
        street = Object.FindFirstObjectByType<WarehouseStreetStudy>();
        Assert.That(street, Is.Not.Null);
        Assert.That(street.IsReady, Is.True, street.FatalError);
        Assert.That(street.FatalError, Is.Null);
    }

    [UnityTearDown]
    public IEnumerator Unload()
    {
        Cursor.lockState = CursorLockMode.None;
        Scene empty = SceneManager.CreateScene("Street test cleanup");
        Scene scene = street.gameObject.scene;
        SceneManager.SetActiveScene(empty);
        yield return SceneManager.UnloadSceneAsync(scene);
    }

    [UnityTest]
    public IEnumerator LoadingEntranceIsPhysicallyOpenAndWalkable()
    {
        street.enabled = false;
        Place(new Vector3(5, 0.2f, -3));
        for (int i = 0; i < 110; i++)
        {
            street.MoveWalker(Vector3.forward, 0.025f);
            yield return null;
        }
        Assert.That(street.Walker.transform.position.z, Is.GreaterThan(2.5f));
        Assert.That(street.Walker.transform.position.y, Is.InRange(0.08f, 0.2f));
        foreach (float x in new[] { 3.5f, 4.4f, 5.25f, 6.1f, 7 })
            Assert.That(Physics.Raycast(new Vector3(x, 1.6f, -2), Vector3.forward, 4), Is.False,
                "The sliding door must leave the entire loading aperture clear.");
    }

    [UnityTest]
    public IEnumerator ThickWallBlocksWalkingAndRays()
    {
        street.enabled = false;
        Place(new Vector3(-2, 0.2f, 1.4f));
        for (int i = 0; i < 65; i++)
        {
            street.MoveWalker(Vector3.right, 0.025f);
            yield return null;
        }
        Assert.That(street.Walker.transform.position.x, Is.LessThan(-0.3f));
        Assert.That(Physics.Raycast(new Vector3(-1, 1.6f, 1.4f), Vector3.right, out RaycastHit hit, 2), Is.True);
        Assert.That(hit.collider.bounds.size.x, Is.GreaterThanOrEqualTo(0.4f));
    }

    [UnityTest]
    public IEnumerator SurfaceUsesRealHeightVariationAndBothMaterialLayers()
    {
        MeshCollider terrain = null;
        foreach (MeshCollider candidate in street.GetComponentsInChildren<MeshCollider>())
            if (candidate.name == "Uneven mud and paving") terrain = candidate;
        Assert.That(terrain, Is.Not.Null);
        float min = float.MaxValue;
        float max = float.MinValue;
        foreach (Vector3 vertex in terrain.sharedMesh.vertices)
        {
            if (vertex.x < -8 || vertex.x > -1) continue;
            min = Mathf.Min(min, vertex.y);
            max = Mathf.Max(max, vertex.y);
        }
        Assert.That(max - min, Is.GreaterThan(0.045f));
        Material ground = Resources.Load<Material>("ShanheStreetGround");
        Assert.That(ground.shader.isSupported, Is.True);
        Assert.That(ground.GetTexture("_MudNormal"), Is.Not.Null);
        Assert.That(ground.GetTexture("_StoneNormal"), Is.Not.Null);
        float low = 1, high = 0;
        foreach (Color color in terrain.sharedMesh.colors) { low = Mathf.Min(low, color.r); high = Mathf.Max(high, color.r); }
        Assert.That(high - low, Is.GreaterThan(0.7f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator ReferenceViewPreservesVisitorAndScannedPropsHaveRealScale()
    {
        Vector3 before = street.Walker.transform.position;
        street.SetReferenceView(false);
        street.NextViewpoint();
        street.NextViewpoint();
        street.SetReferenceView(true);
        Assert.That(street.Walker.transform.position, Is.EqualTo(before));
        Assert.That(street.ReferenceView, Is.True);
        foreach (string resource in new[] { "Crate", "Barrel" })
        {
            GameObject prefab = Resources.Load<GameObject>("StreetProps/" + resource);
            Assert.That(prefab.GetComponent<BoxCollider>().size.y, Is.EqualTo(resource == "Crate" ? 0.350f : 0.930f).Within(0.002f));
            Assert.That(prefab.GetComponentInChildren<MeshFilter>().sharedMesh.vertexCount, Is.GreaterThan(100));
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator ImportedPropsKeepTheirRenderersWhenCpuBatchingCannotReadThem()
    {
        foreach (string resource in new[] { "StreetCrate", "StreetBarrel" })
        {
            Material material = Resources.Load<Material>("Photoscans/" + resource);
            int originals = 0;
            foreach (MeshRenderer renderer in street.GetComponentsInChildren<MeshRenderer>())
            {
                if (renderer.sharedMaterial != material) continue;
                Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
                if (mesh.name.StartsWith("Batched ")) continue;
                originals++;
                Assert.That(renderer.enabled, Is.True, mesh.name + " must remain visible when its imported mesh is GPU-only.");
            }
            Assert.That(originals, Is.GreaterThan(0));
        }
        yield return null;
    }

    [UnityTest]
    public IEnumerator RainwaterIsLevelAndContainedByTheActualTerrain()
    {
        int samples = 0;
        float deepest = 0;
        foreach (MeshFilter filter in street.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.name != "Settled rainwater") continue;
            Vector3[] vertices = filter.sharedMesh.vertices;
            float level = vertices[0].y;
            for (int i = 0; i < vertices.Length; i += 7)
            {
                Vector3 p = filter.transform.TransformPoint(vertices[i]);
                Assert.That(vertices[i].y, Is.EqualTo(level).Within(0.0001f));
                Assert.That(Physics.Raycast(p + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 1), Is.True);
                float depth = p.y - hit.point.y;
                Assert.That(depth, Is.GreaterThanOrEqualTo(-0.002f), "Water must not intersect higher ground.");
                deepest = Mathf.Max(deepest, depth);
                samples++;
            }
        }
        Assert.That(samples, Is.GreaterThan(20));
        Assert.That(deepest, Is.GreaterThan(0.008f), "Standing water must occupy a real depression.");
        float wet = 0;
        foreach (MeshCollider terrain in street.GetComponentsInChildren<MeshCollider>())
            if (terrain.name == "Uneven mud and paving")
                foreach (Color color in terrain.sharedMesh.colors) wet = Mathf.Max(wet, color.g);
        Assert.That(wet, Is.GreaterThan(0.8f));
        yield return null;
    }

    [UnityTest]
    public IEnumerator RubbleHasWalkablePhysicalVolumeRatherThanAFlatScatter()
    {
        int heaps = 0;
        foreach (MeshCollider heap in street.GetComponentsInChildren<MeshCollider>())
        {
            if (heap.name != "Collapsed masonry heap") continue;
            Vector3 start = heap.bounds.center;
            start.y = 2;
            Assert.That(heap.Raycast(new Ray(start, Vector3.down), out RaycastHit hit, 2), Is.True);
            Assert.That(hit.point.y, Is.GreaterThan(0.25f));
            Assert.That(heap.bounds.size.y, Is.GreaterThan(0.35f));
            heaps++;
        }
        Assert.That(heaps, Is.GreaterThanOrEqualTo(2));
        yield return null;
    }

    [UnityTest]
    public IEnumerator MerchantSignsUseBundledGlyphsAndDepthTestedLettering()
    {
        TextMesh[] signs = street.GetComponentsInChildren<TextMesh>();
        Assert.That(signs.Length, Is.GreaterThanOrEqualTo(4));
        foreach (TextMesh sign in signs)
        {
            foreach (char character in sign.text)
                Assert.That(sign.font.HasCharacter(character), Is.True, "Missing bundled sign glyph: " + character);
            Material material = sign.GetComponent<Renderer>().sharedMaterial;
            Assert.That(material.shader.name, Is.EqualTo("Shanhe/WorldText"));
            Assert.That(material.mainTexture, Is.SameAs(sign.font.material.mainTexture));
            Vector3 bounds = sign.GetComponent<Renderer>().bounds.size;
            Assert.That(bounds.y, Is.InRange(0.1f, 0.5f), "Letters must fit the sign board, not cover the facade.");
            Assert.That(Mathf.Max(bounds.x, bounds.z), Is.LessThan(2.4f));
        }
        yield return null;
    }

    private void Place(Vector3 position)
    {
        street.Walker.enabled = false;
        street.Walker.transform.position = position;
        street.Walker.enabled = true;
        Physics.SyncTransforms();
    }
}
