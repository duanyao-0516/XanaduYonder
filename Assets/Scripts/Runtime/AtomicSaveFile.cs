using System;
using System.IO;

namespace XanaduYonder.Runtime
{
    internal static class AtomicSaveFile
    {
        // FileShare.None covers the write. Keep it and the following rename in one commit across store instances.
        private static readonly object CommitLock = new object();

        public static void Write(string path, byte[] encoded, Func<string, bool> canBackUp)
        {
            lock (CommitLock)
            {
                string backup = path + ".bak";
                // Repeated lifecycle checkpoints must keep the last distinct recoverable snapshot.
                if (File.Exists(backup) && HasContents(path, encoded) && canBackUp(backup)) return;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var temporary = path + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(encoded, 0, encoded.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                    File.Replace(temporary, path, canBackUp(path) ? backup : null);
                else
                    File.Move(temporary, path);
            }
        }

        private static bool HasContents(string path, byte[] expected)
        {
            if (!File.Exists(path)) return false;
            try
            {
                using (var stream = File.OpenRead(path))
                {
                    if (stream.Length != expected.Length) return false;
                    byte[] buffer = new byte[Math.Min(8192, expected.Length)];
                    for (int offset = 0; offset < expected.Length;)
                    {
                        int count = stream.Read(buffer, 0, Math.Min(buffer.Length, expected.Length - offset));
                        if (count == 0) return false;
                        for (int i = 0; i < count; i++)
                            if (buffer[i] != expected[offset + i]) return false;
                        offset += count;
                    }
                    return true;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }
    }
}
