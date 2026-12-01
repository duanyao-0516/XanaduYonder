using System;
using System.IO;

namespace XanaduYonder.Runtime
{
    internal static class AtomicSaveFile
    {
        // FileShare.None covers the write. Keep it and the following rename in one commit across store instances.
        internal static readonly object CommitLock = new object();

        public static void Write(string path, byte[] encoded, Func<string, bool> canBackUp, bool archiveInvalidPrimary = true)
        {
            lock (CommitLock)
            {
                string backup = path + ".bak";
                // Repeated lifecycle checkpoints must keep the last distinct recoverable snapshot.
                if (MatchesRecoverableSnapshot(path, encoded, canBackUp)) return;
                var directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                var temporary = path + ".tmp";
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    stream.Write(encoded, 0, encoded.Length);
                    stream.Flush(true);
                }
                if (File.Exists(path))
                {
                    // Preserve the bad primary for recovery without replacing a known-good backup.
                    string previous = canBackUp(path) ? backup : null;
                    if (previous == null && archiveInvalidPrimary) previous = path + ".corrupt-" + Guid.NewGuid().ToString("N");
                    File.Replace(temporary, path, previous);
                }
                else
                    File.Move(temporary, path);
            }
        }

        // Call under CommitLock so checking both files and their following replacement is one decision.
        internal static bool MatchesRecoverableSnapshot(string path, byte[] encoded, Func<string, bool> valid)
        {
            string backup = path + ".bak";
            return File.Exists(backup) && HasContents(path, encoded) && valid(backup);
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
