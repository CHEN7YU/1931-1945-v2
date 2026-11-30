using System;
using System.IO;
using Shanhe.Core;
using UnityEngine;

namespace Shanhe.Prototype
{
    public sealed class ControlSettingsStore
    {
        [Serializable]
        private sealed class Data
        {
            public int Version;
            public int LookPercent;
            public int AimPercent;
        }

        private readonly string path;
        public LookPreferences Current { get; private set; } = LookPreferences.Default;
        public string Error { get; private set; }

        public ControlSettingsStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath)) throw new ArgumentException("A settings path is required.", nameof(filePath));
            path = Path.GetFullPath(filePath);
            try
            {
                Data saved = JsonUtility.FromJson<Data>(File.ReadAllText(path));
                if (saved == null || saved.Version != 1)
                    throw new InvalidDataException("Unsupported or incomplete control settings.");
                Current = new LookPreferences(saved.LookPercent, saved.AimPercent);
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
            catch (Exception error) when (error is IOException || error is InvalidDataException ||
                error is UnauthorizedAccessException || error is ArgumentException)
            {
                Error = "操作设置读取失败，本次使用默认灵敏度；原文件未覆盖。";
                Debug.LogWarning(Error + "\n" + error.Message);
            }
        }

        public bool Apply(LookPreferences preferences)
        {
            Current = preferences ?? throw new ArgumentNullException(nameof(preferences));
            string temporary = null;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                var saved = new Data { Version = 1, LookPercent = Current.LookPercent, AimPercent = Current.AimPercent };
                File.WriteAllText(temporary, JsonUtility.ToJson(saved, true));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                Error = null;
                return true;
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
            {
                Error = "灵敏度已在本次运行中应用，但本地保存失败；可重试。";
                Debug.LogWarning(Error + "\n" + error.Message);
                return false;
            }
            finally
            {
                if (temporary != null && File.Exists(temporary))
                {
                    try { File.Delete(temporary); }
                    catch (Exception error) when (error is IOException || error is UnauthorizedAccessException)
                    {
                        Debug.LogWarning("Could not remove the incomplete control-settings file: " + error.Message);
                    }
                }
            }
        }
    }
}
