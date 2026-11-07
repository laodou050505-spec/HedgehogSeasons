// 菜单“四季/运行逻辑测试”：同步跑 EditMode 测试，把结果写到 Logs/logic_tests.json（方便命令行查看）。
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace Siji.EditorTools
{
    public static class SijiTests
    {
        [MenuItem("四季/运行逻辑测试")]
        public static void Run()
        {
            var api = ScriptableObject.CreateInstance<TestRunnerApi>();
            var cb = new Collector();
            api.RegisterCallbacks(cb);
            api.Execute(new ExecutionSettings(new Filter { testMode = TestMode.EditMode, assemblyNames = new[] { "Siji.Tests.EditMode" } }) { runSynchronously = true });
            api.UnregisterCallbacks(cb);
        }

        class Collector : ICallbacks
        {
            readonly List<string> fails = new List<string>();
            int pass;
            public void RunStarted(ITestAdaptor testsToRun) { }
            public void RunFinished(ITestResultAdaptor result)
            {
                var sb = new StringBuilder();
                sb.Append("{\"pass\":").Append(pass).Append(",\"fail\":").Append(fails.Count).Append(",\"failures\":[");
                for (int i = 0; i < fails.Count; i++) sb.Append(i > 0 ? "," : "").Append('"').Append(fails[i].Replace("\\", "/").Replace("\"", "'").Replace("\n", " ")).Append('"');
                sb.Append("]}");
                Directory.CreateDirectory("Logs");
                File.WriteAllText("Logs/logic_tests.json", sb.ToString());
                Debug.Log($"[四季] 逻辑测试：通过 {pass}，失败 {fails.Count}");
            }
            public void TestStarted(ITestAdaptor test) { }
            public void TestFinished(ITestResultAdaptor result)
            {
                if (result.Test.IsSuite) return;
                if (result.TestStatus == TestStatus.Passed) pass++;
                else if (result.TestStatus == TestStatus.Failed) fails.Add(result.Test.FullName + "：" + result.Message);
            }
        }
    }
}
