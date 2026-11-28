using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;
using WinAuth;
using Xunit;

namespace WinAuth.Tests.Helpers
{
    /// <summary>
    /// プロセス共有状態（LanguageManager.CurrentLanguage / Environment.CurrentDirectory / WinForms STA）
    /// を操作するテストクラス間の並列競合を防止するテストコレクション定義。
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public sealed class SequentialStatefulTestCollection
    {
        public const string Name = "SequentialStatefulTests";
    }

    internal static class StaTestHelper
    {
        public static void RunInSta(Action action)
        {
            Exception? captured = null;
            var thread = new Thread(() =>
            {
                string originalLanguage = LanguageManager.CurrentLanguage;
                try
                {
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    action();
                }
                catch (Exception ex)
                {
                    captured = ex;
                }
                finally
                {
                    LanguageManager.SetLanguage(originalLanguage, false);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();

            if (captured != null)
            {
                ExceptionDispatchInfo.Capture(captured).Throw();
            }
        }
    }

    internal sealed class TempDirectoryScope : IDisposable
    {
        public string DirectoryPath { get; }

        public TempDirectoryScope(string prefix = "WinAuthTest_")
        {
            DirectoryPath = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(DirectoryPath);
        }

        public string GetFilePath(string fileName) => Path.Combine(DirectoryPath, fileName);

        public void Dispose()
        {
            if (!Directory.Exists(DirectoryPath))
            {
                return;
            }

            foreach (string file in Directory.GetFiles(DirectoryPath, "*", SearchOption.AllDirectories))
            {
                FileAttributes attrs = File.GetAttributes(file);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                {
                    File.SetAttributes(file, attrs & ~FileAttributes.ReadOnly);
                }
            }
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}
