using System;
using System.IO;
using Newtonsoft.Json.Linq;
#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
#endif
using XanaduYonder.Core;
using XanaduYonder.Runtime;

namespace XanaduYonder.EditorTools
{
    // These checks use the game's actual codec and disk store in both .NET and Unity.
    public static class PersistenceChecks
    {
        private const string ValidJson = "{\"schemaVersion\":1,\"saveKind\":\"xanaduyonder\",\"game\":{\"schemaVersion\":1,\"gameId\":\"2048\",\"cells\":[2,4,0,0,0,0,0,0,0,0,0,0,0,0,0,0],\"score\":\"4\",\"winState\":1},\"bestScore\":\"16\",\"soundState\":1,\"hapticsState\":2}";

#if UNITY_EDITOR
        [MenuItem("XanaduYonder/Validate persistence")]
#endif
        public static void Run()
        {
            var passed = 0;
            var failed = 0;
            Check("JSON round trip preserves all fields", RoundTrip, ref passed, ref failed);
            Check("Decode accepts explicit valid schema", DecodeKnownPayload, ref passed, ref failed);
            Check("Web feedback revision survives real codec writes", WebFeedbackRevisionCodec, ref passed, ref failed);
            Check("Web feedback import survives ACK failure and process restart", WebFeedbackRecovery, ref passed, ref failed);
            Check("Legacy saves seed best tile from their current board", LegacyBestTile, ref passed, ref failed);
            Check("Best tile survives round trip, restart and real file writes", BestTileHistory, ref passed, ref failed);
            Check("Best tile rejects explicit malformed or impossible fields", RejectInvalidBestTilePayloads, ref passed, ref failed);
            Check("Encode initializes valid best tiles and rejects impossible values", BestTileEncoding, ref passed, ref failed);
            Check("Codec rejects malformed and incompatible payloads", RejectInvalidPayloads, ref passed, ref failed);
            Check("Encode rejects invalid state", RejectInvalidState, ref passed, ref failed);
            Check("Missing save starts without warning", MissingSave, ref passed, ref failed);
            Check("Two writes preserve a recoverable backup", BackupRecovery, ref passed, ref failed);
            Check("Duplicate checkpoints retain the previous distinct state and repair missing backups", DuplicateCheckpoints, ref passed, ref failed);
            Check("Concurrent stores leave two complete committed snapshots", ConcurrentStores, ref passed, ref failed);
            Check("Corrupt files safely return no saved game", CorruptFiles, ref passed, ref failed);
            Check("Write failures are returned to the caller", WriteFailure, ref passed, ref failed);
            Check("Unplayable empty and single-tile saves are rejected", RejectImpossibleBoards, ref passed, ref failed);
            Log($"Persistence checks: {passed} passed, {failed} failed.");
            if (failed != 0)
            {
#if UNITY_EDITOR
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                    return;
                }
#endif
                throw new InvalidOperationException($"{failed} persistence checks failed.");
            }
        }

        private static void Check(string name, Action action, ref int passed, ref int failed)
        {
            try
            {
                action();
                passed++;
                Log("PASS: " + name);
            }
            catch (Exception exception)
            {
                failed++;
                Log("FAIL: " + name + "\n" + exception, true);
            }
        }

        private static void Log(string message, bool error = false)
        {
#if UNITY_EDITOR
            if (error) Debug.LogError(message);
            else Debug.Log(message);
#else
            if (error) Console.Error.WriteLine(message);
            else Console.WriteLine(message);
#endif
        }

        private static void RoundTrip()
        {
            var original = Example();
            original.Game.cells[0] = 2048;
            original.Game.score = 9007199254740993L;
            original.Game.winAcknowledged = true;
            original.BestScore = long.MaxValue;
            original.BestTile = 4096;
            original.SoundEnabled = false;
            original.HapticsEnabled = true;
            var json = JsonSaveCodec.Encode(original);
            Assert(JsonSaveCodec.TryDecode(json, out var decoded, out var reason), reason);
            EqualState(original, decoded);
        }

        private static void DecodeKnownPayload()
        {
            Assert(JsonSaveCodec.TryDecode(ValidJson, out var decoded, out var reason), reason);
            EqualState(Example(), decoded);
        }

        private static void WebFeedbackRevisionCodec()
        {
            const string revision="0cecf090-d8a1-4b59-a383-59c52f0c75c2";
            var json=JObject.Parse(ValidJson);json["webGameFeedbackRevision"]=revision;
            Assert(JsonSaveCodec.TryDecode(json.ToString(),out var decoded,out var reason),reason);
            Assert((string)JObject.Parse(JsonSaveCodec.Encode(decoded))["webGameFeedbackRevision"]==revision,
                "Imported web feedback revision must survive encode/decode, otherwise an unacknowledged journal replays after restart.");
            Assert(JsonSaveCodec.TryDecode(ValidJson,out var legacy,out reason)&&legacy.WebGameFeedbackRevision==null,
                "Old schema 1 without a revision remains readable.");
            Assert(JObject.Parse(JsonSaveCodec.Encode(legacy))["webGameFeedbackRevision"]==null,
                "A missing revision is omitted, not serialized as an invalid supplied null.");
            foreach(var invalid in new JToken[]{JValue.CreateNull(),new JValue(true),new JValue(42),new JValue(""),new JValue("unknown"),new JValue("{0cecf090-d8a1-4b59-a383-59c52f0c75c2}")})
            {
                json["webGameFeedbackRevision"]=invalid;
                Assert(!JsonSaveCodec.TryDecode(json.ToString(),out decoded,out reason),"Malformed supplied web revision accepted: "+invalid);
            }
            var invalidData=Example();invalidData.WebGameFeedbackRevision="invalid";
            ExpectArgumentException(()=>JsonSaveCodec.Encode(invalidData));
        }

        private static void WebFeedbackRecovery()
        {
            const string first="0cecf090-d8a1-4b59-a383-59c52f0c75c2";
            const string next="adc897aa-0d23-4f26-b7cd-05f5a3ac9f27";
            WithDirectory(directory=>
            {
                var store=new LocalSaveStore(directory);var state=Example();
                Assert(state.ImportWebGameFeedback(first,false,true),"First pending edit was not imported.");
                Assert(store.TrySave(state,out var error),error);
                // Native ACK stays failed/pending while the user makes a newer Unity edit.
                state.SoundEnabled=true;state.HapticsEnabled=false;
                Assert(!state.ImportWebGameFeedback(first,false,true)&&state.SoundEnabled&&!state.HapticsEnabled,
                    "Switching web games must not replay the same already imported journal.");
                Assert(store.TrySave(state,out error),error);
                var cold=new LocalSaveStore(directory).Load(out var warning);
                Assert(cold!=null&&warning==null&&cold.WebGameFeedbackRevision==first,"Cold reload lost import identity.");
                Assert(!cold.ImportWebGameFeedback(first,false,true)&&cold.SoundEnabled&&!cold.HapticsEnabled,
                    "Failed native ACK must not roll back newer saved global settings after restart.");
                Assert(cold.ImportWebGameFeedback(next,false,true),"A new native revision must still be imported.");
                Directory.CreateDirectory(store.SavePath+".tmp");
                Assert(!store.TrySave(cold,out error),"The blocked temporary path should fail the real save.");
                var failedRestart=new LocalSaveStore(directory).Load(out warning);
                Assert(failedRestart.WebGameFeedbackRevision==first&&failedRestart.ImportWebGameFeedback(next,false,true),
                    "A failed global write must not mark the new native revision as durably imported.");
                Directory.Delete(store.SavePath+".tmp");
                Assert(store.TrySave(failedRestart,out error),error);
                var saved=new LocalSaveStore(directory).Load(out warning);
                Assert(saved.WebGameFeedbackRevision==next&&!saved.SoundEnabled&&saved.HapticsEnabled,
                    "Successful retry must persist new revision and settings together.");
                File.WriteAllText(store.SavePath,"corrupt");
                var backup=new LocalSaveStore(directory).Load(out warning);
                Assert(backup!=null&&backup.WebGameFeedbackRevision==first&&backup.SoundEnabled&&!backup.HapticsEnabled&&!string.IsNullOrEmpty(warning),
                    "Backup restores its corresponding settings and import identity together.");
            });
        }

        private static void ConcurrentStores()
        {
            WithDirectory(directory =>
            {
                System.Threading.Tasks.Parallel.For(0, 12, i =>
                {
                    var value = Example();
                    value.BestScore = 100 + i;
                    Assert(new LocalSaveStore(directory).TrySave(value, out var writeError), writeError);
                });
                var store = new LocalSaveStore(directory);
                var current = store.Load(out var warning);
                Assert(current != null && warning == null, "Expected a valid primary.");
                Assert(JsonSaveCodec.TryDecode(File.ReadAllText(store.SavePath + ".bak"), out var previous, out var error), error);
                Assert(current.BestScore >= 100 && current.BestScore < 112 && previous.BestScore >= 100 &&
                    previous.BestScore < 112 && current.BestScore != previous.BestScore, "Expected two different commits.");
            });
        }

        private static void LegacyBestTile()
        {
            Assert(JsonSaveCodec.TryDecode(ValidJson, out var decoded, out var reason), reason);
            Assert(decoded.BestTile == 4, "Decoded legacy state must expose an initialized record.");
            Assert(EncodedBestTile(decoded) == 4, "Legacy best tile must start from the saved board maximum.");
            Assert(JsonSaveCodec.TryDecode(ValidJson.Replace("[2,4,", "[1024,4,"), out decoded, out reason), reason);
            Assert(EncodedBestTile(decoded) == 1024, "Legacy migration must inspect every saved tile.");
        }

        private static void BestTileHistory()
        {
            Assert(JsonSaveCodec.TryDecode(WithBestTile("4096"), out var history, out var reason), reason);
            Assert(EncodedBestTile(history) == 4096, "A historical tile larger than the board must survive encoding.");
            history.Game = new GameSnapshot { cells = new[] { 2, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 } };
            WithDirectory(directory =>
            {
                var store = new LocalSaveStore(directory);
                Assert(store.TrySave(history, out var error), error);
                var loaded = new LocalSaveStore(directory).Load(out var warning);
                Assert(string.IsNullOrEmpty(warning), warning);
                Assert(EncodedBestTile(loaded) == 4096, "Restarted board must preserve the historical tile on disk.");
                loaded.Game.cells[0] = 8192;
                Assert(store.TrySave(loaded, out error), error);
                loaded = new LocalSaveStore(directory).Load(out warning);
                Assert(EncodedBestTile(loaded) == 8192, "Writing a newly reached tile must raise the record.");
                loaded.Game.cells[0] = 2;
                Assert(store.TrySave(loaded, out error), error);
                loaded = new LocalSaveStore(directory).Load(out warning);
                Assert(EncodedBestTile(loaded) == 8192, "Later lower boards must retain the reached record.");
                File.WriteAllText(store.SavePath, "broken");
                loaded = new LocalSaveStore(directory).Load(out warning);
                Assert(!string.IsNullOrEmpty(warning), "Record recovery must report backup use.");
                Assert(EncodedBestTile(loaded) == 8192, "Backup recovery must retain its historical record.");
            });
            Assert(JsonSaveCodec.TryDecode(WithBestTile("1073741824"), out history, out reason), reason);
            Assert(EncodedBestTile(history) == 1073741824, "Largest supported tile must round trip.");
        }

        private static void RejectInvalidBestTilePayloads()
        {
            foreach (var field in new[] { "null", "\"4\"", "true", "4.0", "{}", "[]", "0", "1", "-2", "3", "2", "1073741825", "2147483648", "4294967296" })
            {
                Assert(!JsonSaveCodec.TryDecode(WithBestTile(field), out var data, out var reason), "Invalid bestTile accepted: " + field);
                Assert(data == null && !string.IsNullOrWhiteSpace(reason), "Invalid bestTile must expose no partial data: " + field);
            }
            Assert(!JsonSaveCodec.TryDecode(WithBestTile("4,\"bestTile\":8"), out var duplicate, out var duplicateReason),
                "Duplicate bestTile fields must be rejected.");
        }

        private static string WithBestTile(string field)
        {
            return ValidJson.Replace("\"bestScore\":", "\"bestTile\":" + field + ",\"bestScore\":");
        }

        private static void BestTileEncoding()
        {
            var uninitialized = Example();
            uninitialized.BestTile = 0;
            Assert(EncodedBestTile(uninitialized) == 4, "Existing callers may omit the new in-memory record.");
            uninitialized.BestTile = 2;
            Assert(EncodedBestTile(uninitialized) == 4, "A valid in-memory record must advance with the current board.");
            foreach (var tile in new[] { -2, 1, 3, 1073741825, int.MaxValue })
            {
                var invalid = Example();
                invalid.BestTile = tile;
                ExpectArgumentException(() => JsonSaveCodec.Encode(invalid));
            }
        }

        private static int EncodedBestTile(SaveData data)
        {
            var root = JObject.Parse(JsonSaveCodec.Encode(data));
            var token = root["bestTile"];
            Assert(token != null && token.Type == JTokenType.Integer, "Encoded bestTile must be an explicit integer.");
            return (int)token;
        }

        private static void RejectInvalidPayloads()
        {
            var invalid = new[]
            {
                (string)null, "", " ", "{", "null", "[]", "17", "{}",
                ValidJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":2"),
                ValidJson.Replace("\"schemaVersion\":1,", ""),
                ValidJson.Replace("\"schemaVersion\":1", "\"schemaVersion\":\"1\""),
                ValidJson.Replace("\"schemaVersion\":1,", "\"schemaVersion\":1,\"schemaVersion\":1,"),
                ValidJson.Replace("\"game\":{\"schemaVersion\":1", "\"game\":{\"schemaVersion\":2"),
                ValidJson.Replace("\"game\":{\"schemaVersion\":1,", "\"game\":{"),
                ValidJson.Replace("\"saveKind\":\"xanaduyonder\",", ""),
                ValidJson.Replace("\"saveKind\":\"xanaduyonder\"", "\"saveKind\":null"),
                ValidJson.Replace("\"saveKind\":\"xanaduyonder\"", "\"saveKind\":\"unknown\""),
                ValidJson.Replace("\"gameId\":\"2048\",", ""),
                ValidJson.Replace("\"gameId\":\"2048\"", "\"gameId\":null"),
                ValidJson.Replace("\"gameId\":\"2048\"", "\"gameId\":\"other\""),
                ValidJson.Replace("[2,4,0,0,0,0,0,0,0,0,0,0,0,0,0,0]", "null"),
                ValidJson.Replace("[2,4,0,0,0,0,0,0,0,0,0,0,0,0,0,0]", "[]"),
                ValidJson.Replace("[2,4,0,0,0,0,0,0,0,0,0,0,0,0,0,0]", "[2,4]"),
                ValidJson.Replace("[2,4,", "[3,4,"),
                ValidJson.Replace("[2,4,", "[-2,4,"),
                ValidJson.Replace("[2,4,", "[null,4,"),
                ValidJson.Replace("[2,4,", "[\"2\",4,"),
                ValidJson.Replace("[2,4,", "[2.5,4,"),
                ValidJson.Replace("\"score\":\"4\",", ""),
                ValidJson.Replace("\"score\":\"4\"", "\"score\":null"),
                ValidJson.Replace("\"score\":\"4\"", "\"score\":4"),
                ValidJson.Replace("\"score\":\"4\"", "\"score\":\"-1\""),
                ValidJson.Replace("\"score\":\"4\"", "\"score\":\"9223372036854775808\""),
                ValidJson.Replace("\"score\":\"4\"", "\"score\":\"1.5\""),
                ValidJson.Replace("\"bestScore\":\"16\",", ""),
                ValidJson.Replace("\"bestScore\":\"16\"", "\"bestScore\":null"),
                ValidJson.Replace("\"bestScore\":\"16\"", "\"bestScore\":16"),
                ValidJson.Replace("\"bestScore\":\"16\"", "\"bestScore\":\"3\""),
                ValidJson.Replace("\"bestScore\":\"16\"", "\"bestScore\":\"9223372036854775808\""),
                ValidJson.Replace(",\"winState\":1", ""),
                ValidJson.Replace("\"winState\":1", "\"winState\":0"),
                ValidJson.Replace("\"winState\":1", "\"winState\":2"),
                ValidJson.Replace("\"winState\":1", "\"winState\":3"),
                ValidJson.Replace("\"winState\":1", "\"winState\":\"1\""),
                ValidJson.Replace("\"soundState\":1,", ""),
                ValidJson.Replace("\"soundState\":1", "\"soundState\":0"),
                ValidJson.Replace("\"soundState\":1", "\"soundState\":null"),
                ValidJson.Replace("\"soundState\":1", "\"soundState\":true"),
                ValidJson.Replace("\"soundState\":1", "\"soundState\":\"1\""),
                ValidJson.Replace(",\"hapticsState\":2", ""),
                ValidJson.Replace("\"hapticsState\":2", "\"hapticsState\":0"),
                ValidJson.Replace("\"hapticsState\":2", "\"hapticsState\":3"),
                "{\"schemaVersion\":1,\"saveKind\":\"xanaduyonder\",\"game\":null,\"bestScore\":\"16\",\"soundState\":1,\"hapticsState\":2}"
            };
            for (var index = 0; index < invalid.Length; index++)
            {
                Assert(!JsonSaveCodec.TryDecode(invalid[index], out var data, out var reason),
                    "Invalid payload accepted at case " + index + ": " + invalid[index]);
                Assert(data == null, "Rejected payload exposed partial state at case " + index);
                Assert(!string.IsNullOrWhiteSpace(reason), "Missing rejection reason at case " + index);
            }
        }

        private static void RejectInvalidState()
        {
            ExpectArgumentException(() => JsonSaveCodec.Encode(null));
            var invalid = Example();
            invalid.Game = null;
            ExpectArgumentException(() => JsonSaveCodec.Encode(invalid));
            invalid = Example();
            invalid.Game.cells[0] = 3;
            ExpectArgumentException(() => JsonSaveCodec.Encode(invalid));
            invalid = Example();
            invalid.BestScore = invalid.Game.score - 1;
            ExpectArgumentException(() => JsonSaveCodec.Encode(invalid));
        }

        private static void RejectImpossibleBoards()
        {
            foreach (var replacement in new[] { "[0,0,", "[2,0," })
                Assert(!JsonSaveCodec.TryDecode(ValidJson.Replace("[2,4,", replacement), out var data, out var reason),
                    "A persisted game always has at least two occupied cells after spawning.");
            var empty = Example();
            empty.Game.cells = new int[16];
            ExpectArgumentException(() => JsonSaveCodec.Encode(empty));
        }

        private static void MissingSave()
        {
            WithDirectory(directory =>
            {
                var data = new LocalSaveStore(directory).Load(out var warning);
                Assert(data == null, "Missing save should return null.");
                Assert(string.IsNullOrEmpty(warning), "First launch should not warn about missing save.");
            });
        }

        private static void BackupRecovery()
        {
            WithDirectory(directory =>
            {
                var store = new LocalSaveStore(directory);
                var first = Example();
                Assert(store.TrySave(first, out var firstError), firstError);
                Assert(File.Exists(store.SavePath), "Primary save was not written.");
                EqualState(first, store.Load(out var firstWarning));
                Assert(string.IsNullOrEmpty(firstWarning), firstWarning);
                var second = Example();
                second.Game.cells[0] = 8;
                second.Game.score = 12;
                second.BestScore = 32;
                second.BestTile = 8;
                second.SoundEnabled = false;
                Assert(store.TrySave(second, out var secondError), secondError);
                EqualState(second, new LocalSaveStore(directory).Load(out var secondWarning));
                Assert(string.IsNullOrEmpty(secondWarning), secondWarning);
                Assert(File.Exists(store.SavePath + ".bak"), "Second save did not preserve backup.");
                File.WriteAllText(store.SavePath, "{interrupted write");
                EqualState(first, new LocalSaveStore(directory).Load(out var warning));
                Assert(!string.IsNullOrWhiteSpace(warning), "Backup recovery must be reported.");
            });
        }

        private static void DuplicateCheckpoints()
        {
            WithDirectory(directory =>
            {
                var store = new LocalSaveStore(directory);
                var first = Example();
                var second = Example();
                second.SoundEnabled = !first.SoundEnabled;
                Assert(store.TrySave(first, out var error), error);
                Assert(store.TrySave(second, out error), error);
                string main = store.SavePath;
                string backup = main + ".bak";
                File.SetLastWriteTimeUtc(main, new DateTime(2001, 1, 2, 3, 4, 5, DateTimeKind.Utc));
                var written = File.GetLastWriteTimeUtc(main);
                Assert(new LocalSaveStore(directory).TrySave(second, out error), error);
                Assert(File.GetLastWriteTimeUtc(main) == written, "A duplicate checkpoint rewrote the primary.");
                File.WriteAllText(main, "damaged");
                EqualState(first, store.Load(out var warning));
                Assert(warning != null, "Restoring the previous distinct state should report recovery.");

                Assert(store.TrySave(second, out error), error);
                File.Delete(backup);
                Assert(store.TrySave(second, out error), error);
                Assert(File.Exists(backup), "An unchanged primary must replenish a missing backup.");
                File.WriteAllText(backup, "damaged");
                Assert(store.TrySave(second, out error), error);
                File.WriteAllText(main, "damaged");
                EqualState(second, store.Load(out warning));
                Assert(warning != null, "An unchanged primary must repair a damaged backup.");
            });
        }

        private static void CorruptFiles()
        {
            WithDirectory(directory =>
            {
                var store = new LocalSaveStore(directory);
                File.WriteAllText(store.SavePath, "broken");
                File.WriteAllText(store.SavePath + ".bak", "also broken");
                Assert(store.Load(out var warning) == null, "Two corrupt files returned a saved game.");
                Assert(!string.IsNullOrWhiteSpace(warning), "Corrupt files need a user-visible warning.");
                Assert(store.TrySave(Example(), out var error), error);
                var preserved = Directory.GetFiles(directory, "*.corrupt-*");
                Assert(preserved.Length == 1 && File.ReadAllText(preserved[0]) == "broken",
                    "Replacing an unreadable primary must preserve its bytes for recovery.");
            });
        }

        private static void WriteFailure()
        {
            WithDirectory(directory =>
            {
                var store = new LocalSaveStore(directory);
                Directory.Delete(directory, true);
                File.WriteAllText(directory, "not a directory");
                Assert(!store.TrySave(Example(), out var error), "Write into a file path should fail.");
                Assert(!string.IsNullOrWhiteSpace(error), "Write failure must describe the error.");
            });
        }

        private static SaveData Example()
        {
            return new SaveData
            {
                Game = new GameSnapshot { cells = new[] { 2, 4, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, score = 4 },
                BestScore = 16,
                BestTile = 4,
                SoundEnabled = true,
                HapticsEnabled = false
            };
        }

        private static void EqualState(SaveData expected, SaveData actual)
        {
            Assert(actual != null && actual.Game != null, "Decoded save is null.");
            Assert(expected.Game.schemaVersion == actual.Game.schemaVersion, "Game schema changed.");
            Assert(expected.Game.gameId == actual.Game.gameId, "Game identifier changed.");
            Assert(actual.Game.cells != null && actual.Game.cells.Length == 16, "Board dimensions changed.");
            for (var index = 0; index < 16; index++)
                Assert(expected.Game.cells[index] == actual.Game.cells[index], "Cell changed at " + index);
            Assert(expected.Game.score == actual.Game.score, "Score changed.");
            Assert(expected.Game.winAcknowledged == actual.Game.winAcknowledged, "Win acknowledgement changed.");
            Assert(expected.BestScore == actual.BestScore, "Best score changed.");
            Assert(expected.BestTile == actual.BestTile, "Best tile changed.");
            Assert(expected.SoundEnabled == actual.SoundEnabled, "Sound setting changed.");
            Assert(expected.HapticsEnabled == actual.HapticsEnabled, "Haptics setting changed.");
            Assert(expected.WebGameFeedbackRevision == actual.WebGameFeedbackRevision, "Web feedback import revision changed.");
        }

        private static void WithDirectory(Action<string> action)
        {
            var directory = Path.Combine(Path.GetTempPath(), "XanaduYonder-Persistence-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try { action(directory); }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
                if (File.Exists(directory)) File.Delete(directory);
            }
        }

        private static void ExpectArgumentException(Action action)
        {
            try { action(); }
            catch (ArgumentException) { return; }
            throw new InvalidOperationException("Expected ArgumentException for invalid state.");
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
