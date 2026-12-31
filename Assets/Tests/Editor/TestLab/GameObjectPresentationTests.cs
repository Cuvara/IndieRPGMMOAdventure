using System.Text;
using Cuvara.Netcode.Protocol.Messages;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using TestLab;
using UnityEngine;

namespace Tests.Editor
{
    /// <summary>
    /// The pure parts of the testlab's GameObject presentation support (docs/TESTLAB.md,
    /// "Presentation mode and the GameObject path"): mode detection, the Unity-to-wire mapping,
    /// the 9-entry <c>samples.ndjson</c> entity row and the <c>game_event</c> line. The analyzer
    /// and the G11 grader read this text, so the exact output is asserted.
    /// </summary>
    public sealed class GameObjectPresentationTests
    {
        [Test]
        public void Detect_IsGameObjectOnlyWhenAPresenterWasFound()
        {
            Assert.AreEqual("gameobject", PresentationMode.Detect(true));
            Assert.AreEqual("dots", PresentationMode.Detect(false));
            Assert.AreEqual(PresentationMode.GameObject, PresentationMode.Detect(true));
            Assert.AreEqual(PresentationMode.Dots, PresentationMode.Detect(false));
        }

        [Test]
        public void UnityToWire_SwapsYAndZAndRemovesThePivot()
        {
            PresentationMode.UnityToWire(new Vector3(3f, 2.5f, 4f), 1f, out float x, out float y, out float z);

            Assert.AreEqual(3f, x);
            Assert.AreEqual(4f, y);
            Assert.AreEqual(1.5f, z);
        }

        [Test]
        public void UnityToWire_InvertsTheTransformSinkMapping()
        {
            // GameObjectTransformSink writes wire (x, y, z) at Unity (x, z + pivot, y).
            const float pivot = 1f;
            const float wx = -12.25f, wy = 7.5f, wz = 0.75f;
            var drawn = new Vector3(wx, wz + pivot, wy);

            PresentationMode.UnityToWire(drawn, pivot, out float x, out float y, out float z);

            Assert.AreEqual(wx, x, 1e-6f);
            Assert.AreEqual(wy, y, 1e-6f);
            Assert.AreEqual(wz, z, 1e-6f);
        }

        [Test]
        public void UnityToWire_WithPivotZero_IsTheDotsMapping()
        {
            PresentationMode.UnityToWire(new Vector3(1f, 0.5f, 2f), 0f, out float x, out float y, out float z);

            Assert.AreEqual(1f, x);
            Assert.AreEqual(2f, y);
            Assert.AreEqual(0.5f, z);
        }

        [Test]
        public void SampleRow_Received_HasNineEntriesInTheContractOrder()
        {
            var line = new StringBuilder();

            SampleRow.Append(line, false, "p1", "player", true, 1.5f, 2f, 0.5f, true, 1.25f, 2.25f, 0.75f);

            Assert.AreEqual("[\"p1\",\"player\",1,1.5,2,1.25,2.25,0.5,0.75]", line.ToString());
            Assert.AreEqual(SampleRow.ReceivedLength, JArray.Parse(line.ToString()).Count);
        }

        [Test]
        public void SampleRow_NotReceived_HasFiveEntries()
        {
            var line = new StringBuilder();

            SampleRow.Append(line, false, "m1", "mob", false, 1f, 2f, 3f, false, 9f, 9f, 9f);

            Assert.AreEqual("[\"m1\",\"mob\",0,1,2]", line.ToString());
            Assert.AreEqual(SampleRow.RenderedOnlyLength, JArray.Parse(line.ToString()).Count);
        }

        [Test]
        public void SampleRow_KeepsTheOldIndexesForExistingReaders()
        {
            // analyze.py reads rows with len(row) >= 7 and the received position at indexes 5 and 6.
            var line = new StringBuilder();
            SampleRow.Append(line, false, "p2", "player", false, 10f, 20f, 1f, true, 11f, 21f, 2f);
            var row = JArray.Parse(line.ToString());

            Assert.AreEqual("p2", (string)row[0]);
            Assert.AreEqual("player", (string)row[1]);
            Assert.AreEqual(0, (int)row[2]);
            Assert.AreEqual(10f, (float)row[3]);
            Assert.AreEqual(20f, (float)row[4]);
            Assert.AreEqual(11f, (float)row[5]);
            Assert.AreEqual(21f, (float)row[6]);
            Assert.AreEqual(1f, (float)row[7]);
            Assert.AreEqual(2f, (float)row[8]);
        }

        [Test]
        public void SampleRow_Separator_AndNaN()
        {
            var line = new StringBuilder("[");
            SampleRow.Append(line, false, "a", "mob", false, 1f, 1f, 0f, false, 0f, 0f, 0f);
            SampleRow.Append(line, true, "b", "mob", false, float.NaN, 1f, float.PositiveInfinity, true, 2f, 2f, float.NaN);
            line.Append(']');

            Assert.AreEqual("[[\"a\",\"mob\",0,1,1],[\"b\",\"mob\",0,null,1,2,2,null,null]]", line.ToString());
            Assert.AreEqual(2, JArray.Parse(line.ToString()).Count);
        }

        [Test]
        public void GameEvent_Damage_CarriesEveryField()
        {
            string fields = GameEventLine.Fields(42, GameEventType.Damage, "attacker", "victim", 17);

            Assert.AreEqual("\"tick\":42,\"type\":\"Damage\",\"source\":\"attacker\",\"target\":\"victim\",\"amount\":17", fields);
            var parsed = JObject.Parse("{" + fields + "}");
            Assert.AreEqual(42, (long)parsed["tick"]);
            Assert.AreEqual(17, (int)parsed["amount"]);
        }

        [Test]
        public void GameEvent_MissingParticipants_AreNull()
        {
            string death = GameEventLine.Fields(7, GameEventType.Death, string.Empty, "victim", 0);
            string cast = GameEventLine.Fields(8, GameEventType.AbilityCast, "caster", null, 3);

            Assert.AreEqual("\"tick\":7,\"type\":\"Death\",\"source\":null,\"target\":\"victim\",\"amount\":null", death);
            Assert.AreEqual("\"tick\":8,\"type\":\"AbilityCast\",\"source\":\"caster\",\"target\":null,\"amount\":null", cast);
        }

        [Test]
        public void GameEvent_AmountOnlyForTheKindsThatCarryOne()
        {
            Assert.IsTrue(GameEventLine.CarriesAmount(GameEventType.Damage));
            Assert.IsTrue(GameEventLine.CarriesAmount(GameEventType.Heal));
            Assert.IsTrue(GameEventLine.CarriesAmount(GameEventType.XpGain));
            Assert.IsTrue(GameEventLine.CarriesAmount(GameEventType.LevelUp));
            Assert.IsTrue(GameEventLine.CarriesAmount(GameEventType.StatusApplied));
            Assert.IsFalse(GameEventLine.CarriesAmount(GameEventType.Unspecified));
            Assert.IsFalse(GameEventLine.CarriesAmount(GameEventType.Death));
            Assert.IsFalse(GameEventLine.CarriesAmount(GameEventType.AbilityCast));
            Assert.IsFalse(GameEventLine.CarriesAmount(GameEventType.StatusRemoved));
            Assert.IsFalse(GameEventLine.CarriesAmount(GameEventType.ProjectileHit));
        }

        [Test]
        public void GameEvent_EventName_IsExact()
        {
            Assert.AreEqual("game_event", GameEventLine.EventName);
        }

        [Test]
        public void Json_QuoteAndNum_MatchTheRunnerFormat()
        {
            Assert.AreEqual("null", TestLabJson.Quote(null));
            Assert.AreEqual("\"a\\\"b\\\\c\\n\"", TestLabJson.Quote("a\"b\\c\n"));
            Assert.AreEqual("\"\\u0001\"", TestLabJson.Quote("\u0001"));
            Assert.AreEqual("null", TestLabJson.Num(double.NaN));
            Assert.AreEqual("null", TestLabJson.Num(float.NegativeInfinity));
            Assert.AreEqual("0.1", TestLabJson.Num(0.1f));
            Assert.AreEqual("-2.5", TestLabJson.Num(-2.5));
            Assert.AreEqual("true", TestLabJson.Bool(true));
        }
    }
}
