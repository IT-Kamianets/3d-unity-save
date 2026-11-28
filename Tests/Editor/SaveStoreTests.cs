using System;
using System.IO;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace ITKamianets.Engine.Save.Tests
{
    public class SaveStoreTests
    {
        public sealed class Progress
        {
            public int level;
            public string note;
        }

        string _root;
        SaveStore _store;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "save-tests-" + Guid.NewGuid().ToString("N"));
            _store = new SaveStore("game", _root, keepBackup: true);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        [Test]
        public void A_save_reads_back()
        {
            Assert.AreEqual(SaveStatus.Ok, _store.Save("slot", new Progress { level = 3, note = "hi" }));
            var result = _store.Load<Progress>("slot");
            Assert.AreEqual(SaveStatus.Ok, result.Status);
            Assert.AreEqual(3, result.Value.level);
        }

        [Test]
        public void The_previous_good_save_becomes_the_backup()
        {
            _store.Save("slot", new Progress { level = 1 });
            _store.Save("slot", new Progress { level = 2 });
            Assert.AreEqual(1, _store.LoadBackup<Progress>("slot").Value.level);
            Assert.AreEqual(2, _store.Load<Progress>("slot").Value.level);
            Assert.IsFalse(File.Exists(_store.PathFor("slot") + ".tmp"));
        }

        [Test]
        public void A_damaged_envelope_is_set_aside()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_store.PathFor("slot")));
            File.WriteAllText(_store.PathFor("slot"), "{ not json");
            Assert.AreEqual(SaveStatus.Corrupt, _store.Load<Progress>("slot").Status);
            Assert.IsFalse(_store.Exists("slot"));
            Assert.AreEqual(1, Directory.GetFiles(Path.GetDirectoryName(_store.PathFor("slot")), "slot.corrupt-*.json").Length);
        }

        [Test]
        public void A_payload_of_the_wrong_shape_is_reported_and_kept()
        {
            _store.Save("slot", new { level = "not a number" });
            var result = _store.Load<Progress>("slot");
            Assert.AreEqual(SaveStatus.PayloadMismatch, result.Status);
            Assert.IsTrue(_store.Exists("slot"), "a good file with an unexpected payload stays");
        }

        [Test]
        public void A_migration_that_throws_does_not_throw_out_of_load()
        {
            _store.Save("slot", new Progress { level = 1 }, payloadVersion: 1);
            SaveResult<Progress> result = default;
            Assert.DoesNotThrow(() => result = _store.Load<Progress>("slot", 2, (payload, version) => throw new InvalidOperationException("broken")));
            Assert.AreEqual(SaveStatus.PayloadMismatch, result.Status);
            Assert.IsTrue(_store.Exists("slot"));
        }

        [Test]
        public void Date_like_strings_stay_strings()
        {
            const string text = "2026-11-28T10:00:00Z";
            _store.Save("slot", new Progress { note = text });
            JToken seen = null;
            _store.Load<Progress>("slot", 2, (payload, version) => { seen = payload; return payload.ToObject<Progress>(); });
            // Saved as version 1, read as 2: the migration sees the raw payload.
            Assert.AreEqual(JTokenType.String, seen["note"].Type);
            Assert.AreEqual(text, (string)seen["note"]);
            Assert.AreEqual(text, _store.Load<Progress>("slot", 1).Value.note);
        }

        [Test]
        public void An_envelope_that_is_not_an_object_is_damaged()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_store.PathFor("slot")));
            File.WriteAllText(_store.PathFor("slot"), "[1,2,3]");
            Assert.AreEqual(SaveStatus.Corrupt, _store.Load<Progress>("slot").Status);
        }
    }
}
