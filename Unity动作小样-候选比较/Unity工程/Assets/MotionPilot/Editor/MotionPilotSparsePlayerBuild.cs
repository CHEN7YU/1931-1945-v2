using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class MotionPilotSparsePlayerBuild
{
    private const string SourceScene = "Assets/MotionPilot/MotionPilot.unity";
    private const string TemporaryScene = "Assets/MotionPilot/__SparsePlayerDiagnostic.unity";

    public static void Build()
    {
        bool temporaryCreated = false;
        bool succeeded = false;
        try
        {
            string player = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_OUTPUT");
            string evidence = Environment.GetEnvironmentVariable("MOTION_SPARSE_SUPPORT_SET");
            if (string.IsNullOrEmpty(player) || string.IsNullOrEmpty(evidence))
                throw new InvalidOperationException("Set the player output and support evidence paths.");
            player = Path.GetFullPath(player);
            evidence = Path.GetFullPath(evidence);
            if (!string.Equals(Path.GetExtension(player), ".exe", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("The diagnostic player output must be an .exe.");
            string directory = Path.GetDirectoryName(player);
            if (string.IsNullOrEmpty(directory) ||
                (Directory.Exists(directory) && Directory.EnumerateFileSystemEntries(directory).Any()))
                throw new InvalidOperationException("The diagnostic player output directory must be empty.");
            if (File.Exists(TemporaryScene) || File.Exists(TemporaryScene + ".meta"))
                throw new InvalidOperationException("The temporary diagnostic scene path is already in use.");
            Directory.CreateDirectory(directory);

            var scene = EditorSceneManager.OpenScene(SourceScene, OpenSceneMode.Single);
            MotionPilotPlayback playback = UnityEngine.Object.FindFirstObjectByType<MotionPilotPlayback>();
            if (playback == null || playback.kneelAction == null || playback.subject == null ||
                playback.authorDemo == null || playback.authorDemo.animator == null)
                throw new InvalidOperationException("The pilot scene is missing its kneel action.");
            MotionPilotKneelGrounding playableGrounding =
                playback.authorDemo.animator.GetComponent<MotionPilotKneelGrounding>();
            string groundingMode = Environment.GetEnvironmentVariable("MOTION_SPARSE_PLAYER_GROUNDING");
            if (!string.IsNullOrEmpty(groundingMode) && groundingMode != "0" && groundingMode != "1")
                throw new InvalidOperationException("The grounding diagnostic must be 0 or 1.");
            bool useGrounding = groundingMode == "1";
            if (useGrounding && (playableGrounding == null || !playableGrounding.enabled))
                throw new InvalidOperationException("The saved playable grounding is missing or disabled.");
            if (!useGrounding && playableGrounding != null) playableGrounding.enabled = false;
            SkinnedMeshRenderer[] skins = playback.subject.GetComponentsInChildren<SkinnedMeshRenderer>()
                .Where(item => item.enabled && item.gameObject.activeInHierarchy).ToArray();
            if (skins.Length != 1 || skins[0].sharedMesh == null)
                throw new InvalidOperationException("The diagnostic requires the original single body mesh.");
            Mesh mesh = skins[0].sharedMesh;
            Vector3[] vertices = mesh.vertices;
            BoneWeight[] weights = mesh.boneWeights;
            Matrix4x4[] poses = mesh.bindposes;
            Transform[] bones = skins[0].bones;
            if (mesh.isReadable || vertices.Length != mesh.vertexCount ||
                weights.Length != vertices.Length || poses.Length != bones.Length)
                throw new InvalidOperationException("The diagnostic body mesh has unexpected skinning data.");

            var check = playback.authorDemo.animator.gameObject.AddComponent<MotionPilotSparsePlayerCheck>();
            check.action = playback.kneelAction;
            check.expectGrounding = useGrounding;
            check.skin = skins[0];
            check.expectedMesh = mesh;
            check.expectedBones = bones;
            check.bindPoses = poses;
            check.original = LoadSamples(evidence, "original-walk", 0, vertices, weights);
            check.agile = LoadSamples(evidence, "agile-run", 1, vertices, weights);
            if (!EditorSceneManager.SaveScene(scene, TemporaryScene, true))
                throw new InvalidOperationException("Could not save the temporary diagnostic scene.");
            temporaryCreated = true;

            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { TemporaryScene },
                locationPathName = player,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("The diagnostic player build failed: " + report.summary.result);
            Debug.Log("SPARSE PLAYER BUILD: " + player);
            succeeded = true;
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
        finally
        {
            if (temporaryCreated && !AssetDatabase.DeleteAsset(TemporaryScene))
            {
                Debug.LogError("Could not remove the temporary diagnostic scene: " + TemporaryScene);
                succeeded = false;
            }
        }
        EditorApplication.Exit(succeeded ? 0 : 1);
    }

    private static MotionPilotSparsePlayerCheck.VertexSample[] LoadSamples(string root, string directory,
        int variant, Vector3[] vertices, BoneWeight[] weights)
    {
        string path = Path.Combine(root, directory, "evidence.csv");
        string[] lines = File.ReadAllLines(path);
        if (lines.Length < 2)
            throw new InvalidOperationException("The diagnostic support evidence is empty.");
        string[] header = lines[0].Split(',');
        int variantColumn = Array.IndexOf(header, "variant");
        int activeColumn = Array.IndexOf(header, "active");
        int skinColumn = Array.IndexOf(header, "minimum_skin");
        int vertexColumn = Array.IndexOf(header, "minimum_vertex");
        if (variantColumn < 0 || activeColumn < 0 || skinColumn < 0 || vertexColumn < 0)
            throw new InvalidOperationException("The diagnostic support evidence has missing columns.");
        var seen = new HashSet<int>();
        var result = new List<MotionPilotSparsePlayerCheck.VertexSample>();
        for (int row = 1; row < lines.Length; row++)
        {
            string[] cells = lines[row].Split(',');
            if (cells.Length != header.Length)
                throw new InvalidOperationException("The diagnostic support evidence has an invalid row.");
            if (cells[activeColumn] != bool.TrueString) continue;
            int rowVariant = int.Parse(cells[variantColumn], CultureInfo.InvariantCulture);
            int skin = int.Parse(cells[skinColumn], CultureInfo.InvariantCulture);
            int index = int.Parse(cells[vertexColumn], CultureInfo.InvariantCulture);
            if (rowVariant != variant || skin != 0 || index < 0 || index >= vertices.Length)
                throw new InvalidOperationException("The diagnostic support evidence has an invalid vertex.");
            if (seen.Add(index))
                result.Add(new MotionPilotSparsePlayerCheck.VertexSample
                    { position = vertices[index], weights = weights[index] });
        }
        if (result.Count == 0)
            throw new InvalidOperationException("The diagnostic support evidence has no active samples.");
        return result.ToArray();
    }
}
