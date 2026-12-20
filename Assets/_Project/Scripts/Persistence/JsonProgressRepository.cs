using System;
using System.IO;
using StepPlaza.Core;
using UnityEngine;

namespace StepPlaza.Persistence
{
    // Writes to a temp file first and then swaps it in, so a crash mid-save can't break the save file.
    public sealed class JsonProgressRepository : IProgressRepository
    {
        public const string DefaultFileName = "stepplaza-progress.json";

        public JsonProgressRepository(string filePath)
        {
            FilePath = filePath;
        }

        public string FilePath { get; }

        public static JsonProgressRepository InPersistentData() =>
            new(Path.Combine(Application.persistentDataPath, DefaultFileName));

        public ProgressSnapshot Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return new ProgressSnapshot();
                }

                var snapshot = JsonUtility.FromJson<ProgressSnapshot>(File.ReadAllText(FilePath));
                return snapshot ?? new ProgressSnapshot();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
            {
                Debug.LogError($"[StepPlaza] Could not read saved progress from {FilePath}: {exception.Message}. Starting fresh.");
                return new ProgressSnapshot();
            }
        }

        public void Save(ProgressSnapshot snapshot)
        {
            try
            {
                var directory = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                var temporary = FilePath + ".tmp";
                File.WriteAllText(temporary, JsonUtility.ToJson(snapshot, prettyPrint: true));

                if (File.Exists(FilePath))
                {
                    File.Replace(temporary, FilePath, destinationBackupFileName: null);
                }
                else
                {
                    File.Move(temporary, FilePath);
                }
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Debug.LogError($"[StepPlaza] Could not save progress to {FilePath}: {exception.Message}");
            }
        }
    }
}
