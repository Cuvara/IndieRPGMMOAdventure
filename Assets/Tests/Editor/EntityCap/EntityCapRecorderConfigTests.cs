namespace Tests.Editor.EntityCap
{
    using System;
    using System.Reflection;
    using NUnit.Framework;
    using Scripts.Benchmark;
    using UnityEngine;
    using Object = UnityEngine.Object;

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

        [Test]
        public void Config_SetWhileRunning_ThrowsAndKeepsTheConfigInUse()
        {
            // Edit Mode does not call OnEnable for a recorder, so the test drives the lifecycle
            // methods directly. A config is set first: OnEnable then has no throwaway defaults to
            // Destroy, which Edit Mode would refuse.
            var onEnable = typeof(BenchmarkRecorder).GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic);
            var onDisable = typeof(BenchmarkRecorder).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(onEnable, Is.Not.Null, "BenchmarkRecorder.OnEnable");
            Assert.That(onDisable, Is.Not.Null, "BenchmarkRecorder.OnDisable");

            var host = new GameObject("recorder-config-running-test");
            var config = ScriptableObject.CreateInstance<BenchmarkConfig>();
            var replacement = ScriptableObject.CreateInstance<BenchmarkConfig>();
            BenchmarkRecorder recorder = null;
            var enabled = false;
            try
            {
                host.SetActive(false);
                recorder = host.AddComponent<BenchmarkRecorder>();
                recorder.Config = config;

                onEnable.Invoke(recorder, null);
                enabled = true;

                Assert.Throws<InvalidOperationException>(() => recorder.Config = replacement);
                Assert.That(recorder.Config, Is.SameAs(config), "a rejected set leaves the config in use");
            }
            finally
            {
                if (enabled)
                {
                    onDisable.Invoke(recorder, null); // disposes the profiler recorders OnEnable started
                }

                Object.DestroyImmediate(host);
                Object.DestroyImmediate(config);
                Object.DestroyImmediate(replacement);
            }
        }
    }
}
