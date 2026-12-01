using System;
using System.IO;
using System.Text;

namespace XanaduYonder.Runtime.Sheep
{
    public sealed class SheepSaveStore
    {
        public string SavePath { get; private set; }

        public SheepSaveStore(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Save directory is missing.", nameof(directory));
            SavePath = Path.Combine(directory, "sheep-v2.json");
        }

        public SheepSaveData Load(out string warning)
        {
            warning = null;
            if (TryRead(SavePath, out var data, out var mainError)) return data;
            if (TryRead(SavePath + ".bak", out data, out var backupError))
            {
                warning = "旸了个旸存档异常，已恢复最近一次备份。";
                return data;
            }
            if (mainError != null || backupError != null) warning = "旸了个旸存档无法读取，请选择模式重新开始。";
            return null;
        }

        public bool TrySave(SheepSaveData data, out string error)
        {
            error = null;
            try
            {
                // Validate before touching any file; failed model updates retain the last committed game.
                var bytes = new UTF8Encoding(false).GetBytes(SheepSaveCodec.Encode(data));
                AtomicSaveFile.Write(SavePath, bytes, path => TryRead(path, out _, out _), archiveInvalidPrimary: false);
                return true;
            }
            catch (Exception exception) when (IsStorageFailure(exception) || exception is ArgumentException)
            {
                error = exception.Message;
                return false;
            }
        }

        private static bool TryRead(string path, out SheepSaveData data, out string error)
        {
            data = null;
            error = null;
            if (!File.Exists(path)) return false;
            try
            {
                // Bound bytes actually read, including files that grow after opening.
                var buffer = new byte[SheepSaveCodec.MaximumLength + 1];
                var count = 0;
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    while (count < buffer.Length)
                    {
                        var read = stream.Read(buffer, count, buffer.Length - count);
                        if (read == 0) break;
                        count += read;
                    }
                }
                if (count > SheepSaveCodec.MaximumLength)
                {
                    error = "Sheep save file is too large.";
                    return false;
                }
                return SheepSaveCodec.TryDecode(new UTF8Encoding(false, true).GetString(buffer, 0, count), out data, out error);
            }
            catch (Exception exception) when (IsStorageFailure(exception) || exception is DecoderFallbackException)
            {
                error = exception.Message;
                return false;
            }
        }

        private static bool IsStorageFailure(Exception exception)
        {
            return exception is IOException || exception is UnauthorizedAccessException ||
                   exception is System.Security.SecurityException || exception is NotSupportedException;
        }
    }
}
