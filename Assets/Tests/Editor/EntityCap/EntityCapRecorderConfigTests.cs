namespace Tests.Editor.EntityCap
{
    using NUnit.Framework;
    using Scripts.Benchmark;
    using UnityEngine;

    /// <summary>The recorder seam the harness sizes its sample buffer through.</summary>
    public sealed class EntityCapRecorderConfigTests
    {
        [Test]
        public void Config_SetBeforeEnable_IsTheConfigTheRecorderReads()
        {
            var host = new GameObject("recorder-config-test");
            var config = ScriptableObject.CreateInstance<BenchmarkConfig>();
            try
            {
                host.SetActive(false);
                var recorder = host.AddComponent<BenchmarkRecorder>();
                Assert.That(recorder.Config, Is.Null, "a recorder added from code has no config");

                config.MaxExpectedFps = 5000;
                recorder.Config = config;

                Assert.That(recorder.Config, Is.SameAs(config));
                Assert.That(recorder.Config.MaxExpectedFps, Is.EqualTo(5000));
            }
            finally
            {
                Object.DestroyImmediate(host);
                Object.DestroyImmediate(config);
            }
        }
    }
}
