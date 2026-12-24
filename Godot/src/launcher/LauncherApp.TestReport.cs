using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using Godot;
using Refii.Core;
using Refii.Launcher.Core;

namespace Refii.Launcher;

/// <summary>File menu "Save Test Report": the window's side of <see cref="TestReport"/>.</summary>
public partial class LauncherApp
{
	private bool _testReportRunning;

	/// <summary>Saves the report on a worker thread, says where it is and opens that folder.</summary>
	private void SaveTestReport()
	{
		if (_testReportRunning)
		{
			return;
		}

		_testReportRunning = true;
		string root = Engine_AppRoot.Path, logs = Engine_AppRoot.LogsDirectory, system = DescribeSystem();
		string launcherLogs = Path.Combine(OS.GetUserDataDir(), "logs");
		string home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile);
		Task.Run(() =>
		{
			string said;
			bool ok = false;
			try
			{
				said = LauncherText.Format("launcher.test_report.done", Path.GetFileName(TestReport.Write(root, launcherLogs, logs, system, home, DateTime.Now)));
				ok = true;
			}
			catch (Exception exception)
			{
				said = LauncherText.Format("launcher.test_report.failed", exception.Message);
			}

			Callable.From(() =>
			{
				_testReportRunning = false;
				if (!IsInstanceValid(this))
				{
					return;
				}

				Log(said);
				ShowNotice(LauncherText.Get("launcher.menu.save_test_report"), said);
				if (ok)
				{
					OS.ShellOpen(logs);
				}
			}).CallDeferred();
		});
	}

	/// <summary>The report's page about the PC, the engine and what the engine can do on it. Main thread.</summary>
	private static string DescribeSystem()
	{
		var text = new StringBuilder();
		void Line(string label, Func<string> value)
		{
			string said;
			try
			{
				said = value();
			}
			catch (Exception exception)
			{
				said = "unavailable, " + exception.Message;
			}

			text.Append(label).Append(": ").AppendLine(said);
		}

		string directory = Engine_Rtx.LibraryDirectory;
		Line("Saved", () => DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture));
		Line("Launcher built", BuildStamp);
		Line("Engine", () => Engine.GetVersionInfo()["string"].AsString() + ", " + Engine.GetVersionInfo()["hash"].AsString());
		Line("System", () => $"{OS.GetName()} {OS.GetVersion()}");
		Line("Processor", () => $"{OS.GetProcessorName()}, {OS.GetProcessorCount()} threads");
		Line("Memory", () => $"{OS.GetMemoryInfo()["physical"].AsInt64() >> 20} MB");
		Line("Graphics card", () => $"{RenderingServer.GetVideoAdapterName()}, driver {string.Join(' ', OS.GetVideoAdapterDriverInfo())}");
		Line("Launcher draws with", () => $"{RenderingServer.GetCurrentRenderingDriverName()} {RenderingServer.GetVideoAdapterApiVersion()}");
		for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
		{
			int screen = i;
			Line("Screen " + screen, () => $"{DisplayServer.ScreenGetSize(screen)}, " +
				$"{DisplayServer.ScreenGetRefreshRate(screen).ToString("0.##", CultureInfo.InvariantCulture)} Hz");
		}

		Line("DLSS files installed", () => DlssFiles.Installed(directory).ToString());
		Line("FSR 4 files installed", () => FsrFiles.Installed(directory).ToString());
		Line("The engine in this launcher", () => Engine_Rtx.AbilitiesNow().ToString());
		return text.ToString();
	}
}
