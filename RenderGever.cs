using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("RenderGever")]
[assembly: AssemblyCompany("Mickey Perry")]
[assembly: AssemblyProduct("RenderGever - background renders for After Effects")]
[assembly: AssemblyFileVersion("1.2.1.0")]
[assembly: RuntimeCompatibility(WrapNonExceptionThrows = true)]
[assembly: CompilationRelaxations(8)]
[assembly: AssemblyVersion("1.2.1.0")]
internal class Act
{
	public string Id;

	public string Title;

	public string Desc;

	public int Default;

	public bool InAe = true;

	public int Hotkey
	{
		get
		{
			return Cfg.Int("Hotkey." + Id, Default);
		}
		set
		{
			Cfg.Set("Hotkey." + Id, value);
		}
	}
}
internal static class Cfg
{
	public const int ALT = 1;

	public const int CTRL = 2;

	public const int SHIFT = 4;

	public const int WIN = 8;

	public static string Key = "Software\\RenderGever";

	public static readonly Act[] Acts = new Act[2]
	{
		new Act
		{
			Id = "Render",
			Title = "Render in the background",
			Desc = "Renders the queue exactly as it is set in AE",
			Default = 458833
		},
		new Act
		{
			Id = "Show",
			Title = "Show or hide progress",
			Desc = "Works in every program, not only in After Effects",
			Default = 0,
			InAe = false
		}
	};

	public static bool AutoSave
	{
		get
		{
			return Int("AutoSave", 0) != 0;
		}
		set
		{
			Set("AutoSave", value ? 1 : 0);
		}
	}

	public static bool Sound
	{
		get
		{
			return Int("Sound", 1) != 0;
		}
		set
		{
			Set("Sound", value ? 1 : 0);
		}
	}

	public static int Int(string name, int def)
	{
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(Key))
		{
			object obj = ((registryKey == null) ? null : registryKey.GetValue(name));
			return (obj is int) ? ((int)obj) : def;
		}
	}

	public static string Str(string name, string def)
	{
		using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey(Key))
		{
			string text = ((registryKey == null) ? null : (registryKey.GetValue(name) as string));
			return text ?? def;
		}
	}

	public static void Set(string name, object v)
	{
		using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey(Key))
		{
			registryKey.SetValue(name, v);
		}
	}

	public static List<string> Parts(int hk)
	{
		List<string> list = new List<string>();
		int num = hk >> 16;
		int num2 = hk & 0xFFFF;
		if (((uint)num & 8u) != 0)
		{
			list.Add("Win");
		}
		if (((uint)num & 2u) != 0)
		{
			list.Add("Ctrl");
		}
		if (((uint)num & (true ? 1u : 0u)) != 0)
		{
			list.Add("Alt");
		}
		if (((uint)num & 4u) != 0)
		{
			list.Add("Shift");
		}
		if (num2 != 0)
		{
			list.Add(KeyName(num2));
		}
		return list;
	}

	public static string Text(int hk)
	{
		return string.Join("+", Parts(hk));
	}

	private static string KeyName(int vk)
	{
		if (vk >= 48 && vk <= 57)
		{
			return ((char)vk).ToString();
		}
		if (vk >= 96 && vk <= 105)
		{
			return "Num " + (vk - 96);
		}
		switch ((Keys)vk)
		{
		case Keys.Next:
			return "PgDn";
		case Keys.Prior:
			return "PgUp";
		case Keys.Return:
			return "Enter";
		case Keys.Multiply:
			return "Num *";
		case Keys.Add:
			return "Num +";
		case Keys.Subtract:
			return "Num -";
		case Keys.Divide:
			return "Num /";
		case Keys.Decimal:
			return "Num .";
		default:
			if (vk >= 186 && vk <= 226)
			{
				uint num = Native.MapVirtualKey((uint)vk, 2u) & 0x7FFFu;
				if (num > 32)
				{
					return char.ToUpper((char)num).ToString();
				}
			}
			return ((Keys)vk).ToString();
		}
	}
}
internal class AeApp
{
	public int Pid;

	public IntPtr Window;

	public string Exe;

	public string Aerender
	{
		get
		{
			return Path.Combine(Path.GetDirectoryName(Exe), "aerender.exe");
		}
	}
}
internal class AeState
{
	public string Project = "";

	public bool Dirty;

	public int Queued;

	public string Message = "";
}
internal static class Ae
{
	private const string Body = "\nvar proj = app.project, msg = '', allowed = true;\ntry { allowed = app.preferences.getPrefAsLong('Main Pref Section', 'Pref_SCRIPTING_FILE_NETWORK_SECURITY') == 1; } catch (e) {}\nif (!allowed) { var probe = new File(REPLY); allowed = probe.open('w'); if (allowed) probe.close(); }      // the real test: can it write?\nif (!allowed) {      // off on a fresh After Effects: without it no script can answer\n    alert('RenderGever needs one After Effects setting, once:\\n\\nEdit > Preferences > Scripting & Expressions\\nTick \\'Allow Scripts to Write Files and Access Network\\', press OK, then use the hotkey again.', 'RenderGever');\n    return;\n}\nfunction report() {\n    var dirty = 1, queued = 0;\n    try { if (proj.dirty !== undefined) dirty = proj.dirty ? 1 : 0; } catch (e) {}\n    try { var rq = proj.renderQueue; for (var i = 1; i <= rq.numItems; i++) if (rq.item(i).status === RQItemStatus.QUEUED) queued++; } catch (e) {}\n    var f = new File(REPLY); f.encoding = 'UTF-8'; f.lineFeed = 'Unix';\n    if (f.open('w')) { f.write((proj.file ? proj.file.fsName : '') + '\\n' + dirty + '\\n' + queued + '\\n' + String(msg).replace(/[\\r\\n]+/g, ' ') + '\\nEND'); f.close(); }\n}\ntry {\n    if (MODE === 'save') { if (proj.file) proj.save(); else proj.saveWithDialog(); }\n} catch (e) { msg = 'ERR|' + e.toString(); }\nreport();";

	public static IntPtr LastWindow;

	public static string ExeOf(IntPtr hwnd, out int pid)
	{
		pid = 0;
		if (hwnd == IntPtr.Zero)
		{
			return null;
		}
		Native.GetWindowThreadProcessId(hwnd, out pid);
		IntPtr intPtr = Native.OpenProcess(4096, false, pid);
		if (intPtr == IntPtr.Zero)
		{
			return null;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder(1024);
			int size = stringBuilder.Capacity;
			return Native.QueryFullProcessImageName(intPtr, 0, stringBuilder, ref size) ? stringBuilder.ToString() : null;
		}
		finally
		{
			Native.CloseHandle(intPtr);
		}
	}

	public static bool IsAe(string exe)
	{
		if (exe != null)
		{
			return Path.GetFileName(exe).Equals("AfterFX.exe", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static AeApp Find()
	{
		IntPtr[] array = new IntPtr[2]
		{
			Native.GetForegroundWindow(),
			LastWindow
		};
		int pid;
		foreach (IntPtr intPtr in array)
		{
			string exe = ExeOf(intPtr, out pid);
			if (IsAe(exe))
			{
				AeApp aeApp = new AeApp();
				aeApp.Pid = pid;
				aeApp.Window = intPtr;
				aeApp.Exe = exe;
				return aeApp;
			}
		}
		Process[] processesByName = Process.GetProcessesByName("AfterFX");
		foreach (Process process in processesByName)
		{
			if (!(process.MainWindowHandle == IntPtr.Zero))
			{
				string exe2 = ExeOf(process.MainWindowHandle, out pid);
				if (IsAe(exe2))
				{
					AeApp aeApp2 = new AeApp();
					aeApp2.Pid = pid;
					aeApp2.Window = process.MainWindowHandle;
					aeApp2.Exe = exe2;
					return aeApp2;
				}
			}
		}
		return null;
	}

	public static async Task<AeState> Ask(AeApp ae, string mode, int timeoutMs)
	{
		for (int i = 0; i < 100; i++)
		{
			if (!ModifierDown())
			{
				break;
			}
			await Task.Delay(20);
		}
		string run = Path.Combine(Program.DataDir, "run");
		Directory.CreateDirectory(run);
		string id = Guid.NewGuid().ToString("N").Substring(0, 10);
		string reply = Path.Combine(run, id + ".txt");
		string script = Path.Combine(run, id + ".jsx");
		File.WriteAllText(script, Script(mode, reply), new UTF8Encoding(true));
		try
		{
			await ViaCommandLine(ae, script);
			Stopwatch sw = Stopwatch.StartNew();
			while (sw.ElapsedMilliseconds < timeoutMs)
			{
				AeState st = ReadReply(reply);
				if (st != null)
				{
					return st;
				}
				try
				{
					if (Process.GetProcessById(ae.Pid).HasExited)
					{
						return null;
					}
				}
				catch (ArgumentException)
				{
					return null;
				}
				catch
				{
				}
				await Task.Delay(60);
			}
			return null;
		}
		finally
		{
			try
			{
				File.Delete(script);
			}
			catch
			{
			}
			try
			{
				File.Delete(reply);
			}
			catch
			{
			}
		}
	}

	public static AeState ReadReply(string file)
	{
		string text;
		try
		{
			if (!File.Exists(file))
			{
				return null;
			}
			text = File.ReadAllText(file, Encoding.UTF8);
		}
		catch (IOException)
		{
			return null;
		}
		string[] array = text.TrimStart('\ufeff').Replace("\r", "").Split('\n');
		if (array.Length < 5 || array[4] != "END")
		{
			return null;
		}
		int result;
		int.TryParse(array[2], out result);
		AeState aeState = new AeState();
		aeState.Project = array[0].Trim();
		aeState.Dirty = array[1] == "1";
		aeState.Queued = result;
		aeState.Message = array[3];
		return aeState;
	}

	private static bool ModifierDown()
	{
		return new int[5] { 16, 17, 18, 91, 92 }.Any((int k) => (Native.GetAsyncKeyState(k) & 0x8000) != 0);
	}

	private static async Task ViaCommandLine(AeApp ae, string script)
	{
		string path = script;
		if (path.Contains(" "))
		{
			StringBuilder stringBuilder = new StringBuilder(1024);
			if (Native.GetShortPathName(path, stringBuilder, 1024) > 0)
			{
				path = stringBuilder.ToString();
			}
		}
		using (Process p = Process.Start(new ProcessStartInfo(arguments: path.Contains(" ") ? ("-s \"$.evalFile(File('" + path.Replace('\\', '/').Replace("%", "%25").Replace(" ", "%20")
			.Replace("'", "%27") + "'))\"") : ("-r " + path), fileName: ae.Exe)
		{
			UseShellExecute = false,
			WorkingDirectory = Path.GetDirectoryName(ae.Exe)
		}))
		{
			for (int i = 0; i < 100; i++)
			{
				if (p.HasExited)
				{
					break;
				}
				await Task.Delay(50);
			}
		}
		int pid;
		ExeOf(Native.GetForegroundWindow(), out pid);
		if (pid != ae.Pid)
		{
			Native.Activate(ae.Window);
		}
	}

	private static string Js(string s)
	{
		return "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "")
			.Replace("\n", " ") + "\"";
	}

	public static string Script(string mode, string reply)
	{
		return "(function () {\nvar MODE = " + Js(mode) + ", REPLY = " + Js(reply.Replace('\\', '/')) + ";\n\nvar proj = app.project, msg = '', allowed = true;\ntry { allowed = app.preferences.getPrefAsLong('Main Pref Section', 'Pref_SCRIPTING_FILE_NETWORK_SECURITY') == 1; } catch (e) {}\nif (!allowed) { var probe = new File(REPLY); allowed = probe.open('w'); if (allowed) probe.close(); }      // the real test: can it write?\nif (!allowed) {      // off on a fresh After Effects: without it no script can answer\n    alert('RenderGever needs one After Effects setting, once:\\n\\nEdit > Preferences > Scripting & Expressions\\nTick \\'Allow Scripts to Write Files and Access Network\\', press OK, then use the hotkey again.', 'RenderGever');\n    return;\n}\nfunction report() {\n    var dirty = 1, queued = 0;\n    try { if (proj.dirty !== undefined) dirty = proj.dirty ? 1 : 0; } catch (e) {}\n    try { var rq = proj.renderQueue; for (var i = 1; i <= rq.numItems; i++) if (rq.item(i).status === RQItemStatus.QUEUED) queued++; } catch (e) {}\n    var f = new File(REPLY); f.encoding = 'UTF-8'; f.lineFeed = 'Unix';\n    if (f.open('w')) { f.write((proj.file ? proj.file.fsName : '') + '\\n' + dirty + '\\n' + queued + '\\n' + String(msg).replace(/[\\r\\n]+/g, ' ') + '\\nEND'); f.close(); }\n}\ntry {\n    if (MODE === 'save') { if (proj.file) proj.save(); else proj.saveWithDialog(); }\n} catch (e) { msg = 'ERR|' + e.toString(); }\nreport();\n})();\n";
	}
}
internal class Render
{
	public string Project;

	public string Log;

	public string Comp = "";

	public string Output = "";

	public string Error = "";

	public int Queued;

	public int Item;

	public int Done;

	public int Frame;

	public int Total;

	public int Pid;

	public int? Exit;

	public bool Running;

	public bool Cancelled;

	public bool Prep;

	public readonly Stopwatch Clock = new Stopwatch();

	private IntPtr handle;

	private long pos;

	private string rest = "";

	private string dur = "";

	private double fps;

	private Decoder dec;

	public bool Ok
	{
		get
		{
			if (!Running && !Cancelled)
			{
				int? exit = Exit;
				if (exit.GetValueOrDefault() == 0 && exit.HasValue)
				{
					return Done > 0;
				}
			}
			return false;
		}
	}

	public double Fraction
	{
		get
		{
			if (Ok)
			{
				return 1.0;
			}
			double num = ((Item > Done && Total > 0) ? Math.Min(1.0, (double)Frame / (double)Total) : 0.0);
			return Math.Min(1.0, ((double)Done + num) / (double)Math.Max(Queued, Item));
		}
	}

	public string Left
	{
		get
		{
			double fraction = Fraction;
			double totalSeconds = Clock.Elapsed.TotalSeconds;
			if (!Running || !(fraction > 0.03) || !(totalSeconds > 3.0))
			{
				return "";
			}
			return "about " + Time(totalSeconds * (1.0 - fraction) / fraction) + " left";
		}
	}

	public string Status
	{
		get
		{
			if (Running)
			{
				if (!Cancelled)
				{
					if (Item != 0)
					{
						return ((Queued > 1) ? ("Comp " + Math.Min(Item, Queued) + " of " + Queued + ":  ") : "") + Comp;
					}
					return "Starting the renderer...";
				}
				return "Stopping...";
			}
			if (Cancelled)
			{
				return "Stopped";
			}
			if (Ok)
			{
				if (Done != 1)
				{
					return "Done.  " + Done + " comps rendered";
				}
				return "Done.  " + Comp;
			}
			return "Render failed.  " + Why;
		}
	}

	public string Why
	{
		get
		{
			if (!(Error != ""))
			{
				int? exit = Exit;
				if (exit.GetValueOrDefault() != 0 || !exit.HasValue)
				{
					return "The renderer stopped (code " + Exit + "). See the log";
				}
				return "The renderer finished without rendering anything";
			}
			return Error;
		}
	}

	public static Render Start(string aerender, string project, int queued)
	{
		string text = Path.Combine(Program.DataDir, "logs");
		Directory.CreateDirectory(text);
		foreach (FileInfo item in (from f in new DirectoryInfo(text).GetFiles("*.log")
			orderby f.LastWriteTimeUtc descending
			select f).Skip(30))
		{
			try
			{
				item.Delete();
			}
			catch
			{
			}
		}
		Render render = new Render();
		render.Project = project;
		render.Queued = Math.Max(1, queued);
		render.Log = Path.Combine(text, "render_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".log");
		Render render2 = render;
		render2.Launch(aerender, "\"" + aerender + "\" -continueOnMissingFootage -sound " + (Cfg.Sound ? "ON" : "OFF") + " -project \"" + project + "\"");
		render2.Running = true;
		render2.Clock.Start();
		return render2;
	}

	private void Launch(string exe, string cmd)
	{
		Native.SECURITY_ATTRIBUTES sECURITY_ATTRIBUTES = default(Native.SECURITY_ATTRIBUTES);
		sECURITY_ATTRIBUTES.bInherit = true;
		Native.SECURITY_ATTRIBUTES sa = sECURITY_ATTRIBUTES;
		sa.len = Marshal.SizeOf(sa);
		IntPtr intPtr = Native.CreateFile(Log, 1073741824u, 3, ref sa, 2, 128, IntPtr.Zero);
		if (intPtr == new IntPtr(-1))
		{
			throw new Win32Exception();
		}
		IntPtr intPtr2 = Native.CreateFile("NUL", 2147483648u, 3, ref sa, 3, 0, IntPtr.Zero);
		try
		{
			Native.STARTUPINFO sTARTUPINFO = default(Native.STARTUPINFO);
			sTARTUPINFO.dwFlags = 257;
			sTARTUPINFO.hStdInput = intPtr2;
			sTARTUPINFO.hStdOutput = intPtr;
			sTARTUPINFO.hStdError = intPtr;
			Native.STARTUPINFO si = sTARTUPINFO;
			si.cb = Marshal.SizeOf(si);
			Native.PROCESS_INFORMATION pi;
			if (!Native.CreateProcess(exe, new StringBuilder(cmd), IntPtr.Zero, IntPtr.Zero, true, 134217728, IntPtr.Zero, Path.GetDirectoryName(exe), ref si, out pi))
			{
				throw new Win32Exception();
			}
			Native.CloseHandle(pi.hThread);
			handle = pi.hProcess;
			Pid = pi.dwProcessId;
		}
		finally
		{
			Native.CloseHandle(intPtr);
			Native.CloseHandle(intPtr2);
		}
	}

	public void Poll()
	{
		if (!Running || Prep)
		{
			return;
		}
		bool flag = Native.WaitForSingleObject(handle, 0) == 0;
		Read();
		if (flag)
		{
			if (rest.Length > 0)
			{
				Line(rest);
				rest = "";
			}
			int code;
			if (Native.GetExitCodeProcess(handle, out code))
			{
				Exit = code;
			}
			Native.CloseHandle(handle);
			handle = IntPtr.Zero;
			Clock.Stop();
			Running = false;
		}
	}

	private void Read()
	{
		byte[] array2;
		int num;
		try
		{
			using (FileStream fileStream = new FileStream(Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
			{
				if (dec == null)
				{
					if (fileStream.Length < 4)
					{
						return;
					}
					byte[] array = new byte[4];
					fileStream.Read(array, 0, 4);
					dec = ((array[1] == 0 || (array[0] == byte.MaxValue && array[1] == 254)) ? Encoding.Unicode : Encoding.UTF8).GetDecoder();
				}
				if (fileStream.Length <= pos)
				{
					return;
				}
				fileStream.Position = pos;
				array2 = new byte[fileStream.Length - pos];
				num = fileStream.Read(array2, 0, array2.Length);
				pos += num;
			}
		}
		catch (IOException)
		{
			return;
		}
		char[] array3 = new char[dec.GetCharCount(array2, 0, num)];
		dec.GetChars(array2, 0, num, array3, 0);
		string[] array4 = (rest + new string(array3)).Replace("\r", "").Split('\n');
		for (int i = 0; i < array4.Length - 1; i++)
		{
			Line(array4[i]);
		}
		rest = array4[array4.Length - 1];
	}

	public void Line(string s)
	{
		Match match;
		if ((match = Regex.Match(s, "PROGRESS:\\s+\\S+\\s+\\((\\d+)\\):")).Success)
		{
			Frame = int.Parse(match.Groups[1].Value);
			return;
		}
		if ((match = Regex.Match(s, "Starting composition\\s*(.*)$")).Success)
		{
			Item++;
			Frame = (Total = 0);
			dur = "";
			fps = 0.0;
			Comp = Regex.Replace(match.Groups[1].Value, "^[“”\"'\\s]+|[“”\"'\\s.]+$", "");
			return;
		}
		if (s.Contains("Finished composition"))
		{
			Done++;
			if (Total > 0)
			{
				Frame = Total;
			}
			return;
		}
		if ((match = Regex.Match(s, "Output To:\\s*(.+?)\\s*$")).Success)
		{
			Output = match.Groups[1].Value;
			return;
		}
		if ((match = Regex.Match(s, "PROGRESS:\\s+Duration:\\s*(\\S+)")).Success)
		{
			dur = match.Groups[1].Value;
		}
		else if ((match = Regex.Match(s, "PROGRESS:\\s+Frame Rate:\\s*([\\d.]+)")).Success)
		{
			double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out fps);
		}
		else if (s.Contains("ERROR"))
		{
			Error = Regex.Replace(s.Trim(), "^(PROGRESS:|aerender)\\s*", "");
		}
		if (Total != 0 || dur == "" || fps <= 0.0)
		{
			return;
		}
		string[] array = dur.Split(':', ';');
		double[] array2 = new double[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			if (!double.TryParse(array[i], NumberStyles.Float, CultureInfo.InvariantCulture, out array2[i]))
			{
				return;
			}
		}
		if (array.Length == 4)
		{
			Total = (int)Math.Round(((array2[0] * 60.0 + array2[1]) * 60.0 + array2[2]) * fps + array2[3]);
		}
		else if (array.Length == 1)
		{
			Total = (int)array2[0];
		}
	}

	public void Cancel()
	{
		if (Running)
		{
			Cancelled = true;
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "taskkill.exe"), "/PID " + Pid + " /T /F");
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			Process.Start(processStartInfo);
		}
	}

	public static string Time(double sec)
	{
		int num = (int)Math.Max(0.0, sec);
		if (num < 3600)
		{
			return string.Format("{0:00}:{1:00}", num / 60, num % 60);
		}
		return string.Format("{0}:{1:00}:{2:00}", num / 3600, num / 60 % 60, num % 60);
	}
}
internal static class Native
{
	public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int obj, int child, uint thread, uint time);

	public struct SECURITY_ATTRIBUTES
	{
		public int len;

		public IntPtr desc;

		public bool bInherit;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct STARTUPINFO
	{
		public int cb;

		public string r;

		public string desktop;

		public string title;

		public int x;

		public int y;

		public int xs;

		public int ys;

		public int xc;

		public int yc;

		public int fill;

		public int dwFlags;

		public short show;

		public short cbr2;

		public IntPtr r2;

		public IntPtr hStdInput;

		public IntPtr hStdOutput;

		public IntPtr hStdError;
	}

	public struct PROCESS_INFORMATION
	{
		public IntPtr hProcess;

		public IntPtr hThread;

		public int dwProcessId;

		public int dwThreadId;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern IntPtr CreateFile(string name, uint access, int share, ref SECURITY_ATTRIBUTES sa, int disp, int flags, IntPtr tmpl);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	public static extern bool CreateProcess(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, int flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);

	[DllImport("kernel32.dll")]
	public static extern int WaitForSingleObject(IntPtr h, int ms);

	[DllImport("kernel32.dll")]
	public static extern bool GetExitCodeProcess(IntPtr h, out int code);

	[DllImport("kernel32.dll")]
	public static extern IntPtr OpenProcess(int access, bool inherit, int pid);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder sb, ref int size);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetShortPathName(string p, StringBuilder sb, int n);

	[DllImport("kernel32.dll")]
	public static extern bool CloseHandle(IntPtr h);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("user32.dll")]
	public static extern bool SetProcessDPIAware();

	[DllImport("user32.dll")]
	public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc p, int pid, int tid, uint flags);

	[DllImport("user32.dll")]
	public static extern bool UnhookWinEvent(IntPtr h);

	[DllImport("user32.dll")]
	public static extern IntPtr GetForegroundWindow();

	[DllImport("user32.dll")]
	private static extern bool SetForegroundWindow(IntPtr h);

	[DllImport("user32.dll")]
	private static extern bool AttachThreadInput(uint a, uint b, bool attach);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);

	[DllImport("user32.dll")]
	public static extern bool RegisterHotKey(IntPtr h, int id, int mods, int vk);

	[DllImport("user32.dll")]
	public static extern bool UnregisterHotKey(IntPtr h, int id);

	[DllImport("user32.dll")]
	public static extern short GetAsyncKeyState(int vk);

	[DllImport("user32.dll")]
	public static extern uint MapVirtualKey(uint code, uint type);

	[DllImport("user32.dll")]
	public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags);

	[DllImport("user32.dll")]
	public static extern bool ReleaseCapture();

	[DllImport("user32.dll")]
	public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

	public static void Activate(IntPtr h)
	{
		uint currentThreadId = GetCurrentThreadId();
		int pid;
		uint windowThreadProcessId = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
		bool flag = windowThreadProcessId != 0 && windowThreadProcessId != currentThreadId && AttachThreadInput(currentThreadId, windowThreadProcessId, true);
		SetForegroundWindow(h);
		if (flag)
		{
			AttachThreadInput(currentThreadId, windowThreadProcessId, false);
		}
	}
}
internal static class Program
{
	public const string Name = "RenderGever";

	private const string MutexName = "Local\\RenderGeverApp";

	private const string ShowEvent = "Local\\RenderGeverShow";

	public const string ExitEvent = "Local\\RenderGeverExit";

	private static string Local
	{
		get
		{
			return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
		}
	}

	public static string InstallDir
	{
		get
		{
			return Path.Combine(Local, "Programs", "RenderGever");
		}
	}

	public static string InstalledExe
	{
		get
		{
			return Path.Combine(InstallDir, "RenderGever.exe");
		}
	}

	public static string DataDir
	{
		get
		{
			string text = Path.Combine(Local, "RenderGever");
			Directory.CreateDirectory(text);
			return text;
		}
	}

	[STAThread]
	private static void Main(string[] args)
	{
		Native.SetProcessDPIAware();
		Application.EnableVisualStyles();
		Application.SetCompatibleTextRenderingDefault(false);
		Func<string, bool> func = (string s) => args.Any((string a) => a.Equals(s, StringComparison.OrdinalIgnoreCase));
		if (args.Length > 0 && args[0].StartsWith("/test-"))
		{
			Tests.Run(args);
			return;
		}
		bool flag = string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(InstalledExe), StringComparison.OrdinalIgnoreCase);
		if (func("/uninstall"))
		{
			Setup.Uninstall(func("/quiet"));
			return;
		}
		if (func("/install") || !flag)
		{
			try
			{
				Setup.Install();
			}
			catch (Exception ex)
			{
				if (!func("/quiet"))
				{
					MessageBox.Show("RenderGever could not be installed:\n\n" + ex.Message, "RenderGever", MessageBoxButtons.OK, MessageBoxIcon.Hand);
				}
				Environment.ExitCode = 1;
				return;
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(InstalledExe);
			processStartInfo.WorkingDirectory = InstallDir;
			Process.Start(processStartInfo);
			return;
		}
		bool createdNew;
		Mutex obj = new Mutex(true, "Local\\RenderGeverApp", out createdNew);
		if (!createdNew)
		{
			try
			{
				EventWaitHandle.OpenExisting("Local\\RenderGeverShow").Set();
				return;
			}
			catch
			{
				return;
			}
		}
		Application.Run(new App(!func("/tray"), "Local\\RenderGeverShow"));
		GC.KeepAlive(obj);
	}
}
internal static class Setup
{
	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string UninstallKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RenderGever";

	private static string StartLink
	{
		get
		{
			return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "RenderGever.lnk");
		}
	}

	public static bool Autostart
	{
		get
		{
			using (RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			{
				return registryKey != null && registryKey.GetValue("RenderGever") != null;
			}
		}
		set
		{
			using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run"))
			{
				if (value)
				{
					registryKey.SetValue("RenderGever", "\"" + Program.InstalledExe + "\" /tray");
				}
				else
				{
					registryKey.DeleteValue("RenderGever", false);
				}
			}
		}
	}

	public static void Install()
	{
		string installedExe = Program.InstalledExe;
		bool flag = !File.Exists(installedExe);
		Directory.CreateDirectory(Program.InstallDir);
		if (!string.Equals(Path.GetFullPath(Application.ExecutablePath), Path.GetFullPath(installedExe), StringComparison.OrdinalIgnoreCase))
		{
			StopRunning();
			Replace(Application.ExecutablePath, installedExe);
		}
		if (flag)
		{
			Autostart = true;
		}
		using (RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RenderGever"))
		{
			registryKey.SetValue("DisplayName", "RenderGever");
			registryKey.SetValue("DisplayVersion", FileVersionInfo.GetVersionInfo(installedExe).FileVersion);
			registryKey.SetValue("Publisher", "Mickey Perry");
			registryKey.SetValue("DisplayIcon", installedExe);
			registryKey.SetValue("InstallLocation", Program.InstallDir);
			registryKey.SetValue("UninstallString", "\"" + installedExe + "\" /uninstall");
			registryKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
			registryKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
		}
		try
		{
			Shortcut(StartLink, installedExe);
		}
		catch
		{
		}
	}

	public static void Uninstall(bool quiet)
	{
		if (quiet || MessageBox.Show("Remove RenderGever from this PC?", "RenderGever", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
		{
			StopRunning();
			Autostart = false;
			Registry.CurrentUser.DeleteSubKeyTree("Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\RenderGever", false);
			Registry.CurrentUser.DeleteSubKeyTree(Cfg.Key, false);
			try
			{
				File.Delete(StartLink);
			}
			catch
			{
			}
			try
			{
				Directory.Delete(Program.DataDir, true);
			}
			catch
			{
			}
			ProcessStartInfo processStartInfo = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "cmd.exe"), "/d /c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"" + Program.InstallDir + "\"");
			processStartInfo.CreateNoWindow = true;
			processStartInfo.UseShellExecute = false;
			processStartInfo.WorkingDirectory = Path.GetTempPath();
			Process.Start(processStartInfo);
			if (!quiet)
			{
				MessageBox.Show("RenderGever was removed.", "RenderGever");
			}
		}
	}

	private static List<Process> Others()
	{
		int me = Process.GetCurrentProcess().Id;
		return (from p in Process.GetProcessesByName("RenderGever")
			where p.Id != me
			select p).ToList();
	}

	private static void StopRunning()
	{
		try
		{
			EventWaitHandle.OpenExisting("Local\\RenderGeverExit").Set();
		}
		catch
		{
		}
		for (int i = 0; i < 40; i++)
		{
			if (Others().Count == 0)
			{
				return;
			}
			Thread.Sleep(100);
		}
		foreach (Process item in Others())
		{
			try
			{
				item.Kill();
				item.WaitForExit(3000);
			}
			catch
			{
			}
		}
	}

	private static void Replace(string src, string dst)
	{
		string[] files = Directory.GetFiles(Path.GetDirectoryName(dst), "*.old");
		foreach (string path in files)
		{
			try
			{
				File.Delete(path);
			}
			catch
			{
			}
		}
		try
		{
			File.Copy(src, dst, true);
			return;
		}
		catch (IOException)
		{
		}
		catch (UnauthorizedAccessException)
		{
		}
		File.Move(dst, dst + "." + DateTime.Now.Ticks + ".old");
		File.Copy(src, dst, true);
	}

	private static void Shortcut(string lnk, string target)
	{
		Type typeFromProgID = Type.GetTypeFromProgID("WScript.Shell");
		object target2 = Activator.CreateInstance(typeFromProgID);
		object obj = typeFromProgID.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, target2, new object[1] { lnk });
		Type type = obj.GetType();
		type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, obj, new object[1] { target });
		type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, obj, new object[1] { Path.GetDirectoryName(target) });
		type.InvokeMember("Description", BindingFlags.SetProperty, null, obj, new object[1] { "RenderGever - background renders for After Effects" });
		type.InvokeMember("Save", BindingFlags.InvokeMethod, null, obj, null);
	}
}
internal class App : Form
{
	private const string NoAnswer = "Close any open dialog in After Effects. Also check Preferences > Scripting & Expressions > Allow Scripts to Write Files.";

	private readonly NotifyIcon tray;

	private readonly ContextMenuStrip menu = new ContextMenuStrip();

	private readonly System.Windows.Forms.Timer tick = new System.Windows.Forms.Timer
	{
		Interval = 300
	};

	private readonly Native.WinEventProc hookProc;

	private readonly IntPtr hook;

	private readonly bool[] bound = new bool[Cfg.Acts.Length];

	private readonly bool[] refused = new bool[Cfg.Acts.Length];

	private Render render;

	private ProgressPane progress;

	private SettingsPane settings;

	private bool busy;

	private bool aeFront;

	private bool paused;

	public App(bool openSettings, string showEvent)
	{
		base.ShowInTaskbar = false;
		Text = "RenderGever host";
		CreateHandle();
		tray = new NotifyIcon
		{
			Icon = Ui.AppIcon,
			Text = "RenderGever",
			ContextMenuStrip = menu,
			Visible = true
		};
		NotifyIcon notifyIcon = tray;
		MouseEventHandler value = delegate(object s, MouseEventArgs e)
		{
			if (e.Button == MouseButtons.Left)
			{
				if (render != null)
				{
					ToggleProgress();
				}
				else
				{
					OpenSettings();
				}
			}
		};
		notifyIcon.MouseClick += value;
		menu.Opening += delegate(object s, CancelEventArgs e)
		{
			BuildMenu();
			e.Cancel = false;
		};
		BuildMenu();
		Listen(showEvent, true, OpenSettings);
		Listen("Local\\RenderGeverExit", false, Quit);
		hookProc = delegate
		{
			CheckFront();
		};
		hook = Native.SetWinEventHook(3u, 3u, IntPtr.Zero, hookProc, 0, 0, 0u);
		tick.Tick += delegate
		{
			Tick();
		};
		tick.Start();
		CheckFront();
		Bind();
		if (openSettings)
		{
			BeginInvoke(new Action(OpenSettings));
		}
	}

	protected override void SetVisibleCore(bool v)
	{
		base.SetVisibleCore(false);
	}

	private void Listen(string name, bool again, Action a)
	{
		EventWaitHandle ev = new EventWaitHandle(false, EventResetMode.AutoReset, name);
		Thread thread = new Thread((ThreadStart)delegate
		{
			do
			{
				ev.WaitOne();
				try
				{
					BeginInvoke(a);
				}
				catch
				{
					break;
				}
			}
			while (again);
		});
		thread.IsBackground = true;
		thread.Start();
	}

	private void BuildMenu()
	{
		menu.Items.Clear();
		Act[] acts = Cfg.Acts;
		foreach (Act act in acts)
		{
			Act x = act;
			if (x.Id != "Show" || render != null)
			{
				menu.Items.Add(new ToolStripMenuItem(x.Title, null, delegate
				{
					Do(x);
				})
				{
					ShortcutKeyDisplayString = Cfg.Text(x.Hotkey)
				});
			}
		}
		menu.Items.Add(new ToolStripSeparator());
		menu.Items.Add(new ToolStripMenuItem("Hotkeys and settings...", null, delegate
		{
			OpenSettings();
		})
		{
			Font = new Font(menu.Font, FontStyle.Bold)
		});
		menu.Items.Add("Exit", null, delegate
		{
			if (render == null || !render.Running || AskPane.Show("Exit RenderGever?", "The render keeps going without its progress window.", "Exit", "Cancel") == 0)
			{
				Quit();
			}
		});
	}

	private void CheckFront()
	{
		IntPtr foregroundWindow = Native.GetForegroundWindow();
		int pid;
		bool flag = Ae.IsAe(Ae.ExeOf(foregroundWindow, out pid));
		if (flag)
		{
			Ae.LastWindow = foregroundWindow;
		}
		if (flag != aeFront)
		{
			aeFront = flag;
			Bind();
		}
	}

	private void Bind()
	{
		for (int i = 0; i < Cfg.Acts.Length; i++)
		{
			if (bound[i])
			{
				Native.UnregisterHotKey(base.Handle, i + 1);
				bound[i] = false;
			}
			int hotkey = Cfg.Acts[i].Hotkey;
			if (hotkey == 0)
			{
				refused[i] = false;
			}
			if (hotkey == 0 || paused)
			{
				continue;
			}
			refused[i] = !Native.RegisterHotKey(base.Handle, i + 1, (hotkey >> 16) | 0x4000, hotkey & 0xFFFF);
			if (!refused[i])
			{
				if (aeFront || !Cfg.Acts[i].InAe)
				{
					bound[i] = true;
				}
				else
				{
					Native.UnregisterHotKey(base.Handle, i + 1);
				}
			}
		}
	}

	protected override void WndProc(ref Message m)
	{
		if (m.Msg == 786)
		{
			int num = m.WParam.ToInt32() - 1;
			if (num >= 0 && num < Cfg.Acts.Length)
			{
				Do(Cfg.Acts[num]);
			}
		}
		base.WndProc(ref m);
	}

	private async void Do(Act a)
	{
		if (a.Id == "Show")
		{
			ToggleProgress();
		}
		else if (a.Id == "Render" && render != null && render.Running)
		{
			progress.Reveal();
		}
		else
		{
			if (busy)
			{
				return;
			}
			busy = true;
			try
			{
				int num = default(int);
				int num2 = num;
				int num3 = 0;
				try
				{
					await StartRender();
				}
				catch (Exception ex)
				{
					Toast.Show("That didn't work", ex.Message, true);
				}
			}
			finally
			{
				busy = false;
			}
		}
	}

	private async Task StartRender()
	{
		AeApp ae = Ae.Find();
		if (ae == null)
		{
			Toast.Show("After Effects isn't open", "Open the project you want to render first.", true);
			return;
		}
		if (!File.Exists(ae.Aerender))
		{
			Toast.Show("aerender.exe is missing", "It should be next to AfterFX.exe in this After Effects.", true);
			return;
		}
		Render before = render;
		render = new Render
		{
			Prep = true,
			Running = true
		};
		if (progress == null)
		{
			progress = new ProgressPane(() => render, OpenSettings);
		}
		progress.Announce(ae.Window);
		try
		{
			await Prepare(ae);
		}
		finally
		{
			if (render.Prep)
			{
				progress.Hide();
				render = before;
			}
		}
	}

	private async Task Prepare(AeApp ae)
	{
		AeState st = await Ae.Ask(ae, "state", 12000);
		if (st == null)
		{
			Toast.Show("After Effects didn't answer", "Close any open dialog in After Effects. Also check Preferences > Scripting & Expressions > Allow Scripts to Write Files.", true);
			return;
		}
		if (st.Queued < 1)
		{
			Toast.Show("The Render Queue is empty", "Add a comp to it, then try again.", true);
			return;
		}
		bool never = st.Project == "";
		bool save = false;
		if (never)
		{
			if (AskPane.Show("Save the project first?", "This project was never saved. The render reads it from disk.", "Save and render", "Cancel") != 0)
			{
				return;
			}
			save = true;
		}
		else if (st.Dirty)
		{
			int num = ((!Cfg.AutoSave) ? AskPane.Show("Save your changes first?", "The render reads the project from disk, so unsaved changes and newly queued comps won't be in it.", "Save and render", "Render last save", "Cancel") : 0);
			if (num == 2)
			{
				return;
			}
			save = num == 0;
		}
		if (save)
		{
			Native.Activate(ae.Window);
			st = await Ae.Ask(ae, "save", 180000);
			if (st == null || st.Project == "" || st.Message.StartsWith("ERR"))
			{
				Toast.Show("Nothing was rendered", "The project wasn't saved.", true);
				return;
			}
		}
		render = Render.Start(ae.Aerender, st.Project, st.Queued);
		progress.Started();
	}

	private void Tick()
	{
		CheckFront();
		if (render != null && render.Running && !render.Prep)
		{
			render.Poll();
			progress.Invalidate();
			string text = (render.Running ? ("RenderGever: " + (int)(render.Fraction * 100.0) + "%" + ((render.Left != "") ? (", " + render.Left) : "")) : "RenderGever");
			if (tray.Text != text)
			{
				tray.Text = text;
			}
			if (!render.Running)
			{
				progress.Finished();
			}
		}
	}

	private void ToggleProgress()
	{
		if (render == null)
		{
			Toast.Show("Nothing is rendering", "", false);
		}
		else if (progress.Visible)
		{
			progress.Hide();
		}
		else
		{
			progress.Reveal();
		}
	}

	private void OpenSettings()
	{
		if (settings == null)
		{
			settings = new SettingsPane(delegate
			{
				paused = false;
				Bind();
			}, delegate
			{
				paused = true;
				Bind();
			}, (Act a) => refused[Array.IndexOf(Cfg.Acts, a)]);
			settings.FormClosed += delegate
			{
				settings = null;
			};
		}
		Bind();
		settings.Show();
		Native.Activate(settings.Handle);
	}

	private void Quit()
	{
		Native.UnhookWinEvent(hook);
		tray.Visible = false;
		Environment.Exit(0);
	}
}
internal static class Tests
{
	public static void Run(string[] a)
	{
		Cfg.Key = "Software\\RenderGeverTest";
		try
		{
			if (a[0] == "/test-script")
			{
				File.WriteAllText(a[3], Ae.Script(a[1], a[2]));
			}
			else if (a[0] == "/test-shots")
			{
				Shots(a[1]);
			}
			else if (a[0] == "/test-hotkeys")
			{
				File.WriteAllText(a[1], Hotkeys());
			}
			else if (a[0] == "/test-render")
			{
				Render render = Render.Start(a[1], a[2], int.Parse(a[3]));
				StringBuilder stringBuilder = new StringBuilder();
				Stopwatch stopwatch = Stopwatch.StartNew();
				string text = "";
				while (render.Running)
				{
					Thread.Sleep(100);
					render.Poll();
					string text2 = string.Format("{0:0}% item {1} done {2} frame {3}/{4} | {5}", render.Fraction * 100.0, render.Item, render.Done, render.Frame, render.Total, render.Status);
					if (text2 != text)
					{
						stringBuilder.AppendLine(text = text2);
					}
					if (a.Length > 5 && stopwatch.ElapsedMilliseconds > int.Parse(a[5]) && !render.Cancelled)
					{
						render.Cancel();
					}
				}
				stringBuilder.AppendLine("exit " + render.Exit + " ok " + render.Ok + " out " + render.Output);
				File.WriteAllText(a[4], stringBuilder.ToString());
			}
			else if (a[0] == "/test-box")
			{
				Render r = new Render
				{
					Prep = true,
					Running = true
				};
				ProgressPane pane = new ProgressPane(() => r, delegate
				{
				});
				StringBuilder log = new StringBuilder();
				Stopwatch sw = Stopwatch.StartNew();
				string last = "";
				bool ended = false;
				IntPtr foregroundWindow = Native.GetForegroundWindow();
				pane.Announce(foregroundWindow);
				System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
				timer.Interval = 100;
				System.Windows.Forms.Timer timer2 = timer;
				timer2.Tick += delegate
				{
					if (r.Prep && sw.ElapsedMilliseconds > 900)
					{
						r = Render.Start(a[1], "C:\\x\\Intro_V02.aep", 2);
						pane.Started();
					}
					if (r.Running && !r.Prep)
					{
						r.Poll();
						pane.Invalidate();
						if (!r.Running)
						{
							pane.Finished();
						}
					}
					int pid;
					Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out pid);
					string text3 = (r.Prep ? "prep" : ((!r.Running) ? ("ended ok=" + r.Ok) : ((r.Item == 0) ? "starting" : "rendering"))) + " | size " + pane.Width + "x" + pane.Height + " | on screen " + Screen.FromControl(pane).WorkingArea.Contains(pane.Bounds) + " | took focus " + (pid == Process.GetCurrentProcess().Id);
					if (text3 != last)
					{
						log.AppendLine(((double)sw.ElapsedMilliseconds / 1000.0).ToString("0.0") + "s " + (last = text3));
					}
					if (!r.Running && !ended)
					{
						ended = true;
						sw.Restart();
					}
					if (ended && sw.ElapsedMilliseconds > 1500)
					{
						File.WriteAllText(a[2], log.ToString());
						Application.Exit();
					}
				};
				timer2.Start();
				Application.Run();
			}
			else if (a[0] == "/test-ask")
			{
				AeApp ae = Ae.Find();
				AeState aeState = ((ae == null) ? null : Task.Run(() => Ae.Ask(ae, a[1], 12000)).Result);
				File.WriteAllText(a[2], (ae == null) ? "no AE" : ((aeState == null) ? "no answer" : ("project=" + aeState.Project + "\ndirty=" + aeState.Dirty + "\nqueued=" + aeState.Queued + "\nmsg=" + aeState.Message)));
			}
		}
		finally
		{
			Registry.CurrentUser.DeleteSubKeyTree(Cfg.Key, false);
		}
	}

	private static string Hotkeys()
	{
		StringBuilder o = new StringBuilder();
		Action<string> action = delegate(string s)
		{
			o.AppendLine(s + ": " + string.Join(" | ", Cfg.Acts.Select((Act x) => x.Id + "=" + Cfg.Text(x.Hotkey))));
		};
		SettingsPane settingsPane = new SettingsPane(delegate
		{
		}, delegate
		{
		}, (Act x) => false);
		action("defaults");
		settingsPane.Rebind(Cfg.Acts[0]);
		settingsPane.Pressed(Keys.F9 | Keys.Shift | Keys.Control);
		action("Render <- ctrl+shift+f9");
		settingsPane.Rebind(Cfg.Acts[1]);
		settingsPane.Pressed(Keys.R);
		action("Show <- plain R, refused");
		settingsPane.Pressed(Keys.F9 | Keys.Shift | Keys.Control);
		action("Show <- duplicate, refused");
		settingsPane.Pressed(Keys.F10);
		action("Show <- f10");
		settingsPane.Rebind(Cfg.Acts[0]);
		settingsPane.Pressed(Keys.Escape);
		action("esc keeps Render");
		return o.ToString();
	}

	private static void Shots(string d)
	{
		string project = "C:\\x\\Logo Reveal_V04.aep";
		Render run = new Render
		{
			Project = project,
			Queued = 3,
			Item = 2,
			Done = 1,
			Frame = 298,
			Total = 555,
			Comp = "Logo reveal, long version",
			Running = true
		};
		Render bad = new Render
		{
			Project = project,
			Queued = 1,
			Item = 1,
			Frame = 12,
			Total = 100,
			Error = "After Effects error: file is missing.",
			Exit = 1
		};
		Render ok = new Render
		{
			Project = project,
			Queued = 1,
			Item = 1,
			Done = 1,
			Frame = 100,
			Total = 100,
			Comp = "Main comp",
			Exit = 0
		};
		Render prep = new Render
		{
			Prep = true,
			Running = true
		};
		Render begun = new Render
		{
			Project = project,
			Queued = 3,
			Running = true
		};
		Shot(new ProgressPane(() => prep, null), d, "prep");
		Shot(new ProgressPane(() => begun, null), d, "started");
		ProgressPane progressPane = new ProgressPane(() => run, null);
		progressPane.CreateControl();
		progressPane.Fold(true);
		Shot(progressPane, d, "mini");
		Shot(new ProgressPane(() => run, null), d, "progress");
		Shot(new ProgressPane(() => bad, null), d, "failed");
		Shot(new ProgressPane(() => ok, null), d, "done");
		SettingsPane settingsPane = new SettingsPane(delegate
		{
		}, delegate
		{
		}, (Act x) => x.Id == "Render");
		settingsPane.Rebind(Cfg.Acts[1]);
		Shot(settingsPane, d, "settings");
		Shot(new AskPane("Save your changes first?", "The render reads the project from disk, so unsaved changes and newly queued comps won't be in it.", new string[3] { "Save and render", "Render last save", "Cancel" }), d, "ask");
		Shot(new Toast("The Render Queue is empty", "Add a comp to it, then try again.", true), d, "toast");
	}

	private static void Shot(Form f, string dir, string name)
	{
		f.CreateControl();
		using (Bitmap bitmap = new Bitmap(f.Width, f.Height))
		{
			f.DrawToBitmap(bitmap, new Rectangle(0, 0, f.Width, f.Height));
			bitmap.Save(Path.Combine(dir, name + ".png"));
		}
		f.Dispose();
	}
}
internal static class Ui
{
	public static readonly Color Bg = Color.FromArgb(27, 27, 31);

	public static readonly Color Raise = Color.FromArgb(40, 40, 46);

	public static readonly Color Hot = Color.FromArgb(54, 54, 62);

	public static readonly Color Edge = Color.FromArgb(62, 62, 72);

	public static readonly Color Rule = Color.FromArgb(44, 44, 51);

	public static readonly Color Ink = Color.FromArgb(242, 242, 245);

	public static readonly Color Dim = Color.FromArgb(160, 160, 172);

	public static readonly Color Acc = Color.FromArgb(255, 178, 62);

	public static readonly Color Acc2 = Color.FromArgb(255, 106, 61);

	public static readonly Color Good = Color.FromArgb(78, 201, 140);

	public static readonly Color Bad = Color.FromArgb(255, 122, 112);

	public static readonly Color OnAcc = Color.FromArgb(38, 20, 0);

	private static float scale;

	private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();

	public static float S
	{
		get
		{
			if (scale == 0f)
			{
				using (Graphics graphics = Graphics.FromHwnd(IntPtr.Zero))
				{
					scale = graphics.DpiX / 96f;
				}
			}
			return scale;
		}
	}

	public static Icon AppIcon
	{
		get
		{
			try
			{
				return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
			}
			catch
			{
				return SystemIcons.Application;
			}
		}
	}

	public static Font F(float px, bool bold)
	{
		string key = px + (bold ? "b" : "");
		Font value;
		if (!fonts.TryGetValue(key, out value))
		{
			value = (fonts[key] = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", px, GraphicsUnit.Pixel));
		}
		return value;
	}

	public static GraphicsPath Round(RectangleF r, float d)
	{
		GraphicsPath graphicsPath = new GraphicsPath();
		d = Math.Min(d, Math.Min(r.Width, r.Height));
		if (d <= 0f)
		{
			graphicsPath.AddRectangle(r);
			return graphicsPath;
		}
		graphicsPath.AddArc(r.X, r.Y, d, d, 180f, 90f);
		graphicsPath.AddArc(r.Right - d, r.Y, d, d, 270f, 90f);
		graphicsPath.AddArc(r.Right - d, r.Bottom - d, d, d, 0f, 90f);
		graphicsPath.AddArc(r.X, r.Bottom - d, d, d, 90f, 90f);
		graphicsPath.CloseFigure();
		return graphicsPath;
	}

	public static void Fill(Graphics g, Color c, RectangleF r, float d)
	{
		using (SolidBrush brush = new SolidBrush(c))
		{
			using (GraphicsPath path = Round(r, d))
			{
				g.FillPath(brush, path);
			}
		}
	}

	public static void Text(Graphics g, string s, float px, bool bold, Color c, RectangleF r, StringAlignment h = StringAlignment.Near, bool wrap = false)
	{
		using (SolidBrush brush = new SolidBrush(c))
		{
			StringFormat stringFormat = new StringFormat(StringFormat.GenericTypographic);
			stringFormat.Alignment = h;
			stringFormat.LineAlignment = ((!wrap) ? StringAlignment.Center : StringAlignment.Near);
			stringFormat.Trimming = StringTrimming.EllipsisCharacter;
			using (StringFormat stringFormat2 = stringFormat)
			{
				stringFormat2.FormatFlags = (wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap);
				g.DrawString(s, F(px, bold), brush, r, stringFormat2);
			}
		}
	}

	public static void Face(Graphics g, RectangleF r, double fill, float drop, float phase, Color? mouth = null)
	{
		GraphicsState gstate = g.Save();
		g.TranslateTransform(r.X, r.Y);
		g.ScaleTransform(r.Width / 512f, r.Height / 512f);
		Color color = Color.FromArgb(34, 22, 20);
		RectangleF rectangleF = new RectangleF(0f, 0f, 512f, 512f);
		using (LinearGradientBrush brush = new LinearGradientBrush(RectangleF.Inflate(rectangleF, 2f, 2f), Color.FromArgb(255, 190, 70), Color.FromArgb(255, 92, 56), 62f))
		{
			using (GraphicsPath path = Round(rectangleF, 230f))
			{
				g.FillPath(brush, path);
				g.SetClip(path, CombineMode.Intersect);
			}
		}
		GraphicsState gstate2 = g.Save();
		g.TranslateTransform(0f, -300f * drop);
		using (SolidBrush brush2 = new SolidBrush(color))
		{
			g.FillRectangle(brush2, 60, 146, 392, 36);
			int[] array = new int[2] { 80, 270 };
			foreach (int num in array)
			{
				Fill(g, color, new RectangleF(num, 150f, 162f, 124f), 104f);
				g.FillRectangle(brush2, num, 150, 162, 50);
			}
		}
		using (SolidBrush brush3 = new SolidBrush(Color.FromArgb(150, 120, 110)))
		{
			int[] array2 = new int[2] { 80, 270 };
			foreach (int num2 in array2)
			{
				g.FillPolygon(brush3, new PointF[4]
				{
					new PointF(num2 + 62, 178f),
					new PointF(num2 + 92, 178f),
					new PointF(num2 + 50, 246f),
					new PointF(num2 + 26, 232f)
				});
			}
		}
		g.Restore(gstate2);
		Fill(g, color, new RectangleF(100f, 330f, 312f, 78f), 78f);
		float num3 = 284f;
		float num4 = ((fill < 0.0) ? 100f : ((float)((double)num3 * fill)));
		float num5 = ((fill < 0.0) ? ((num3 - 100f) * (0.5f - 0.5f * (float)Math.Cos((double)phase * Math.PI * 2.0))) : 0f);
		if (num4 >= 6f)
		{
			Fill(g, mouth ?? Color.White, new RectangleF(114f + num5, 344f, Math.Max(50f, num4), 50f), 50f);
		}
		g.Restore(gstate);
	}

	public static float Width(Graphics g, string s, float px, bool bold)
	{
		return g.MeasureString(s, F(px, bold), 4000, StringFormat.GenericTypographic).Width;
	}
}
internal class Btn
{
	public RectangleF R;

	public string Text;

	public int Kind;

	public Action Click;
}
internal abstract class Pane : Form
{
	protected readonly List<Btn> Btns = new List<Btn>();

	protected Btn Hover;

	protected float W;

	protected float H;

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ClassStyle |= 131072;
			return createParams;
		}
	}

	protected Pane(float w, float h)
	{
		W = w;
		H = h;
		base.AutoScaleMode = AutoScaleMode.None;
		base.FormBorderStyle = FormBorderStyle.None;
		base.StartPosition = FormStartPosition.Manual;
		DoubleBuffered = true;
		BackColor = Ui.Bg;
		base.KeyPreview = true;
		base.Icon = Ui.AppIcon;
		Text = "RenderGever";
		base.ClientSize = new Size((int)(w * Ui.S), (int)(h * Ui.S));
	}

	protected void BottomRight()
	{
		Rectangle workingArea = Screen.PrimaryScreen.WorkingArea;
		base.Location = new Point(workingArea.Right - base.Width - 24, workingArea.Bottom - base.Height - 24);
	}

	protected void Center()
	{
		Rectangle workingArea = Screen.FromPoint(Cursor.Position).WorkingArea;
		base.Location = new Point(workingArea.X + (workingArea.Width - base.Width) / 2, workingArea.Y + Math.Max(0, (workingArea.Height - base.Height) / 2));
	}

	protected void Add(float x, float y, float w, float h, string text, int kind, Action click)
	{
		Btns.Add(new Btn
		{
			R = new RectangleF(x, y, w, h),
			Text = text,
			Kind = kind,
			Click = click
		});
	}

	protected void CloseX(Action a)
	{
		Add(W - 38f, 10f, 28f, 28f, "✕", 2, a);
	}

	private Btn At(Point p)
	{
		return Btns.LastOrDefault((Btn b) => b.R.Contains((float)p.X / Ui.S, (float)p.Y / Ui.S));
	}

	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		int val = 2;
		int val2 = ColorTranslator.ToWin32(Ui.Edge);
		if (Native.DwmSetWindowAttribute(base.Handle, 33, ref val, 4) == 0)
		{
			Native.DwmSetWindowAttribute(base.Handle, 34, ref val2, 4);
		}
	}

	protected override void OnMouseMove(MouseEventArgs e)
	{
		Btn btn = At(e.Location);
		if (btn != Hover)
		{
			Hover = btn;
			Cursor = ((btn != null) ? Cursors.Hand : Cursors.Default);
			Invalidate();
		}
		base.OnMouseMove(e);
	}

	protected override void OnMouseLeave(EventArgs e)
	{
		Hover = null;
		Invalidate();
		base.OnMouseLeave(e);
	}

	protected override void OnMouseDown(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left && At(e.Location) == null)
		{
			Point location = base.Location;
			Native.ReleaseCapture();
			Native.SendMessage(base.Handle, 161, (IntPtr)2, IntPtr.Zero);
			if (base.Location == location)
			{
				Tapped();
			}
		}
		base.OnMouseDown(e);
	}

	protected override void OnMouseClick(MouseEventArgs e)
	{
		if (e.Button == MouseButtons.Left)
		{
			Btn btn = At(e.Location);
			if (btn != null)
			{
				btn.Click();
			}
		}
		base.OnMouseClick(e);
	}

	protected override void OnPaint(PaintEventArgs e)
	{
		Graphics graphics = e.Graphics;
		graphics.SmoothingMode = SmoothingMode.AntiAlias;
		graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
		graphics.ScaleTransform(Ui.S, Ui.S);
		Draw(graphics);
		foreach (Btn btn in Btns)
		{
			if (btn.Kind == 3)
			{
				continue;
			}
			bool flag = Hover != null && Hover.R == btn.R;
			if (btn.Kind == 1)
			{
				using (LinearGradientBrush brush = new LinearGradientBrush(RectangleF.Inflate(btn.R, 1f, 1f), flag ? Ui.Acc2 : Ui.Acc, flag ? Ui.Acc : Ui.Acc2, 0f))
				{
					using (GraphicsPath path = Ui.Round(btn.R, 12f))
					{
						graphics.FillPath(brush, path);
					}
				}
			}
			else if (btn.Kind == 0 || flag)
			{
				Ui.Fill(graphics, flag ? Ui.Hot : Ui.Raise, btn.R, 12f);
			}
			Ui.Text(graphics, btn.Text, (btn.Text.Length == 1) ? 12 : 13, btn.Kind != 2, (btn.Kind == 1) ? Ui.OnAcc : ((btn.Kind == 2 && !flag) ? Ui.Dim : Ui.Ink), btn.R, StringAlignment.Center);
		}
	}

	protected virtual void Tapped()
	{
	}

	protected void Border(Color c)
	{
		int val = ColorTranslator.ToWin32(c);
		if (base.IsHandleCreated)
		{
			Native.DwmSetWindowAttribute(base.Handle, 34, ref val, 4);
		}
	}

	protected abstract void Draw(Graphics g);
}
internal class ProgressPane : Pane
{
	private const float FullW = 460f;

	private const float FullH = 226f;

	private const float MiniW = 236f;

	private const float MiniH = 60f;

	private readonly Func<Render> render;

	private readonly Action settings;

	private readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer
	{
		Interval = 33
	};

	private readonly Stopwatch shown = new Stopwatch();

	private bool mini;

	private bool pinned;

	private string phase = "";

	private int rise;

	protected override bool ShowWithoutActivation
	{
		get
		{
			return true;
		}
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 8;
			return createParams;
		}
	}

	public ProgressPane(Func<Render> r, Action settings)
		: base(460f, 226f)
	{
		render = r;
		this.settings = settings;
		base.ShowInTaskbar = true;
		BottomRight();
		Build();
		System.Windows.Forms.Timer timer = anim;
		EventHandler value = delegate
		{
			Animate();
		};
		timer.Tick += value;
		base.VisibleChanged += delegate
		{
			anim.Enabled = base.Visible;
		};
	}

	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if (e.CloseReason == CloseReason.UserClosing)
		{
			e.Cancel = true;
			Hide();
		}
		base.OnFormClosing(e);
	}

	private static string PhaseOf(Render r)
	{
		if (!r.Prep)
		{
			if (!r.Running)
			{
				if (!r.Ok)
				{
					if (!r.Cancelled)
					{
						return "bad";
					}
					return "stopped";
				}
				return "ok";
			}
			return "run";
		}
		return "prep";
	}

	private static Color Tone(Render r)
	{
		if (!r.Running)
		{
			if (!r.Ok)
			{
				if (!r.Cancelled)
				{
					return Ui.Bad;
				}
				return Ui.Dim;
			}
			return Ui.Good;
		}
		return Ui.Acc;
	}

	private void Build()
	{
		Btns.Clear();
		Hover = null;
		Render render = this.render();
		phase = PhaseOf(render);
		if (mini)
		{
			Add(W - 34f, 16f, 26f, 28f, "✕", 2, base.Hide);
			return;
		}
		CloseX(base.Hide);
		if (phase == "run")
		{
			Add(W - 70f, 10f, 28f, 28f, "–", 2, delegate
			{
				Fold(true);
			});
		}
		if (!(phase == "prep"))
		{
			Add(20f, H - 50f, 112f, 32f, "Open folder", (phase == "ok") ? 1 : 0, delegate
			{
				OpenFolder(this.render());
			});
			Add(140f, H - 50f, 56f, 32f, "Log", 0, delegate
			{
				Process.Start("notepad.exe", "\"" + this.render().Log + "\"");
			});
			Add(204f, H - 50f, 78f, 32f, "Settings", 0, settings);
			Add(W - 20f - 96f, H - 50f, 96f, 32f, render.Running ? "Stop" : "Close", 0, Stop);
		}
	}

	public void Fold(bool small)
	{
		mini = small;
		pinned = !small;
		W = (small ? 236f : 460f);
		H = (small ? 60f : 226f);
		int num = (int)(W * Ui.S);
		int num2 = (int)(H * Ui.S);
		Rectangle workingArea = Screen.FromControl(this).WorkingArea;
		SetBounds(Math.Max(workingArea.X, Math.Min(base.Right, workingArea.Right) - num), Math.Max(workingArea.Y, Math.Min(base.Bottom, workingArea.Bottom) - num2), num, num2);
		Build();
		Invalidate();
	}

	protected override void Tapped()
	{
		if (mini)
		{
			Fold(false);
		}
	}

	public void Announce(IntPtr ae)
	{
		Fold(false);
		pinned = false;
		shown.Restart();
		Rectangle workingArea = Screen.FromHandle(ae).WorkingArea;
		rise = (SystemInformation.UIEffectsEnabled ? 10 : 0);
		base.Location = new Point(workingArea.Right - base.Width - 24, workingArea.Bottom - base.Height - 24 + rise * 4);
		Reveal();
	}

	public void Started()
	{
		shown.Restart();
		pinned = false;
		Reveal();
	}

	public void Finished()
	{
		Fold(false);
		Reveal();
	}

	public void Reveal()
	{
		if (!base.Visible)
		{
			Show();
		}
		Native.SetWindowPos(base.Handle, new IntPtr(-1), 0, 0, 0, 0, 19);
		Border(Tone(render()));
		Invalidate();
	}

	private void Animate()
	{
		Render render = this.render();
		if (render != null)
		{
			if (rise > 0)
			{
				rise--;
				base.Top -= 4;
			}
			if (PhaseOf(render) != phase)
			{
				Build();
				Border(Tone(render));
			}
			if (phase == "run" && !mini && !pinned && shown.ElapsedMilliseconds > 7000 && !base.Bounds.Contains(Cursor.Position))
			{
				Fold(true);
			}
			if (render.Running && (render.Item == 0 || shown.ElapsedMilliseconds < 1500))
			{
				Invalidate();
			}
		}
	}

	private void Stop()
	{
		Render render = this.render();
		if (!render.Running)
		{
			Hide();
		}
		else if (!render.Cancelled && AskPane.Show("Stop the render?", "Finished comps are kept. The one rendering now won't be complete.", "Stop render", "Keep rendering") == 0)
		{
			render.Cancel();
		}
	}

	private static void OpenFolder(Render r)
	{
		if (File.Exists(r.Output))
		{
			Process.Start("explorer.exe", "/select,\"" + r.Output + "\"");
			return;
		}
		string text = null;
		try
		{
			text = Path.GetDirectoryName(r.Output);
		}
		catch (ArgumentException)
		{
		}
		Process.Start("explorer.exe", "\"" + (Directory.Exists(text) ? text : Path.GetDirectoryName(r.Project)) + "\"");
	}

	protected override void Draw(Graphics g)
	{
		Render render = this.render();
		if (render == null)
		{
			return;
		}
		bool flag = render.Running && render.Item == 0;
		double fraction = render.Fraction;
		string text = (flag ? "" : ((int)(fraction * 100.0) + "%"));
		string fileName = Path.GetFileName(render.Project);
		Color color = Tone(render);
		string text2 = ((render.Running && !flag) ? (text + "  ") : "") + "RenderGever";
		if (Text != text2)
		{
			Text = text2;
		}
		float num = (shown.IsRunning ? shown.ElapsedMilliseconds : 9999);
		float drop = (SystemInformation.UIEffectsEnabled ? ((float)Math.Pow(1f - Math.Min(1f, num / 550f), 3.0)) : 0f);
		float ph = num % 1600f / 1600f;
		double fill = (flag ? (-1.0) : ((render.Running || render.Ok) ? fraction : 0.0));
		if (mini)
		{
			Ui.Face(g, new RectangleF(12f, 11f, 38f, 38f), fill, 0f, ph);
			Ui.Text(g, flag ? "Starting" : text, 17f, true, Ui.Ink, new RectangleF(62f, 9f, 70f, 24f));
			Ui.Text(g, (render.Left == "") ? "" : render.Left.Replace("about ", ""), 12f, false, Ui.Dim, new RectangleF(104f, 10f, W - 144f, 24f), StringAlignment.Far);
			Bar(g, new RectangleF(62f, 40f, W - 102f, 6f), fraction, flag, ph, color);
			return;
		}
		Ui.Text(g, "RenderGever", 12.5f, true, Ui.Acc, new RectangleF(20f, 12f, 200f, 24f));
		Ui.Face(g, new RectangleF(20f, 48f, 64f, 64f), fill, drop, ph);
		string s = (render.Prep ? "Getting ready" : (flag ? "Render started" : (render.Running ? render.Comp : (render.Ok ? "Render finished" : (render.Cancelled ? "Render stopped" : "Render failed")))));
		string s2 = (render.Prep ? "Reading the Render Queue" : ((render.Running && render.Cancelled) ? "Stopping" : (flag ? ("Opening " + fileName) : (render.Running ? (((render.Queued > 1) ? (Math.Min(render.Item, render.Queued) + " of " + render.Queued + " in ") : "") + fileName) : (render.Ok ? (((render.Done == 1) ? render.Comp : (render.Done + " comps")) + " in " + Render.Time(render.Clock.Elapsed.TotalSeconds)) : (render.Cancelled ? fileName : render.Why))))));
		float num2 = W - 100f - 20f - (float)((!(text == "")) ? 96 : 0);
		Ui.Text(g, s, 19f, true, render.Running ? Ui.Ink : color, new RectangleF(100f, 50f, num2, 28f));
		Ui.Text(g, s2, 13f, false, Ui.Dim, new RectangleF(100f, 80f, (render.Running || render.Ok) ? num2 : (W - 120f), 22f));
		if (text != "" && (render.Running || render.Ok))
		{
			Ui.Text(g, text, 30f, true, render.Running ? Ui.Ink : color, new RectangleF(W - 116f, 54f, 96f, 44f), StringAlignment.Far);
		}
		Bar(g, new RectangleF(20f, 128f, W - 40f, 8f), fraction, flag, ph, color);
		if (render.Item > 0 && render.Running)
		{
			Ui.Text(g, "Frame " + render.Frame + ((render.Total > 0) ? (" of " + render.Total) : ""), 12.5f, false, Ui.Dim, new RectangleF(20f, 144f, 200f, 20f));
		}
		string left = render.Left;
		if (render.Running && !render.Prep)
		{
			Ui.Text(g, Render.Time(render.Clock.Elapsed.TotalSeconds) + ((left != "") ? (", " + left) : ""), 12.5f, false, Ui.Dim, new RectangleF(W - 240f, 144f, 220f, 20f), StringAlignment.Far);
		}
	}

	private static void Bar(Graphics g, RectangleF bar, double f, bool busy, float ph, Color tone)
	{
		Ui.Fill(g, Ui.Raise, bar, bar.Height);
		float num = (busy ? (bar.Width * 0.28f) : ((float)((double)bar.Width * f)));
		float num2 = (busy ? ((bar.Width - num) * (0.5f - 0.5f * (float)Math.Cos((double)ph * Math.PI * 2.0))) : 0f);
		if (!(num >= 1f))
		{
			return;
		}
		using (LinearGradientBrush brush = new LinearGradientBrush(RectangleF.Inflate(bar, 1f, 1f), (tone == Ui.Acc) ? Ui.Acc2 : tone, tone, 0f))
		{
			using (GraphicsPath path = Ui.Round(new RectangleF(bar.X + num2, bar.Y, Math.Max(bar.Height, num), bar.Height), bar.Height))
			{
				g.FillPath(brush, path);
			}
		}
	}
}
internal class AskPane : Pane
{
	private int answer;

	private readonly string title;

	private readonly string text;

	public AskPane(string title, string text, string[] buttons)
		: base(520f, 172f)
	{
		this.title = title;
		this.text = text;
		base.TopMost = true;
		base.ShowInTaskbar = false;
		answer = buttons.Length - 1;
		float num = 86f;
		using (Graphics g = CreateGraphics())
		{
			for (int j = 0; j < buttons.Length; j++)
			{
				int i = j;
				float num2 = Ui.Width(g, buttons[j], 13f, true) + 32f;
				Add(num, H - 54f, num2, 34f, buttons[j], (j == 0) ? 1 : 0, delegate
				{
					answer = i;
					Close();
				});
				num += num2 + 8f;
			}
		}
		Center();
		base.KeyDown += delegate(object s, KeyEventArgs e)
		{
			if (e.KeyCode == Keys.Escape)
			{
				Close();
			}
			else if (e.KeyCode == Keys.Return)
			{
				answer = 0;
				Close();
			}
		};
		base.Shown += delegate
		{
			Native.Activate(base.Handle);
		};
	}

	public static int Show(string title, string text, params string[] buttons)
	{
		using (AskPane askPane = new AskPane(title, text, buttons))
		{
			askPane.ShowDialog();
			return askPane.answer;
		}
	}

	protected override void Draw(Graphics g)
	{
		Ui.Face(g, new RectangleF(22f, 22f, 48f, 48f), 0.65, 0f, 0f);
		Ui.Text(g, title, 18f, true, Ui.Ink, new RectangleF(86f, 18f, W - 108f, 28f));
		Ui.Text(g, text, 13.5f, false, Ui.Dim, new RectangleF(86f, 50f, W - 108f, 62f), StringAlignment.Near, true);
	}
}
internal class Toast : Pane
{
	private static Toast open;

	private readonly string title;

	private readonly string text;

	private readonly bool bad;

	private int life;

	private readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer
	{
		Interval = 100
	};

	protected override bool ShowWithoutActivation
	{
		get
		{
			return true;
		}
	}

	protected override CreateParams CreateParams
	{
		get
		{
			CreateParams createParams = base.CreateParams;
			createParams.ExStyle |= 134217864;
			return createParams;
		}
	}

	public Toast(string title, string text, bool bad)
		: base(400f, (text == "") ? 56 : 98)
	{
		Toast toast = this;
		this.title = title;
		this.text = text;
		this.bad = bad;
		base.ShowInTaskbar = false;
		BottomRight();
		CloseX(base.Close);
		t.Tick += delegate
		{
			if (toast.Bounds.Contains(Cursor.Position))
			{
				toast.life = 0;
			}
			else if (++toast.life > (bad ? 80 : 35))
			{
				toast.Close();
			}
		};
		t.Start();
	}

	public static void Show(string title, string text, bool bad)
	{
		if (open != null)
		{
			open.Close();
		}
		open = new Toast(title, text, bad);
		open.Show();
	}

	protected override void OnFormClosed(FormClosedEventArgs e)
	{
		t.Stop();
		if (open == this)
		{
			open = null;
		}
		base.OnFormClosed(e);
	}

	protected override void Draw(Graphics g)
	{
		Ui.Face(g, new RectangleF(18f, 16f, 32f, 32f), (!bad) ? 1 : 0, 0f, 0f);
		Ui.Text(g, title, 14f, true, Ui.Ink, new RectangleF(64f, 16f, W - 106f, 24f));
		if (text != "")
		{
			Ui.Text(g, text, 12.5f, false, Ui.Dim, new RectangleF(64f, 42f, W - 86f, 52f), StringAlignment.Near, true);
		}
	}
}
internal class SettingsPane : Pane
{
	private const float RowY = 92f;

	private const float RowH = 56f;

	private static readonly float RowsEnd = 92f + 56f * (float)Cfg.Acts.Length;

	private static readonly float OptY = RowsEnd + 44f;

	private readonly Action rebind;

	private readonly Action release;

	private readonly Func<Act, bool> taken;

	private Act capturing;

	private int held;

	private string note = "";

	private bool noteBad;

	public SettingsPane(Action rebind, Action release, Func<Act, bool> taken)
		: base(600f, 434f)
	{
		this.rebind = rebind;
		this.release = release;
		this.taken = taken;
		Text = "RenderGever settings";
		base.ShowInTaskbar = true;
		Center();
		Build();
		EventHandler value = delegate
		{
			EndCapture();
		};
		base.Deactivate += value;
		base.FormClosed += delegate
		{
			EndCapture();
		};
	}

	private void Build()
	{
		Btns.Clear();
		Hover = null;
		CloseX(base.Close);
		for (int i = 0; i < Cfg.Acts.Length; i++)
		{
			Act a = Cfg.Acts[i];
			float num = 92f + (float)i * 56f;
			Add(330f, num + 10f, 210f, 36f, "", 3, delegate
			{
				Rebind(a);
			});
			if (a.Hotkey != 0)
			{
				Add(548f, num + 14f, 28f, 28f, "✕", 2, delegate
				{
					EndCapture();
					a.Hotkey = 0;
					Changed(a.Title + " has no hotkey now.", false);
				});
			}
		}
		Add(W - 190f, RowsEnd + 5f, 168f, 28f, "Restore default hotkeys", 2, delegate
		{
			EndCapture();
			Act[] acts = Cfg.Acts;
			foreach (Act act in acts)
			{
				act.Hotkey = act.Default;
			}
			Changed("Default hotkeys are back.", false);
		});
		Add(22f, OptY, W - 44f, 36f, "", 3, delegate
		{
			Cfg.AutoSave = !Cfg.AutoSave;
			Invalidate();
		});
		Add(22f, OptY + 40f, W - 44f, 36f, "", 3, delegate
		{
			Cfg.Sound = !Cfg.Sound;
			Invalidate();
		});
		Add(22f, OptY + 80f, W - 44f, 36f, "", 3, delegate
		{
			Setup.Autostart = !Setup.Autostart;
			Invalidate();
		});
		Add(W - 122f, H - 52f, 100f, 34f, "Done", 1, base.Close);
	}

	private void Changed(string n, bool bad)
	{
		rebind();
		note = n;
		noteBad = bad;
		Build();
		Invalidate();
	}

	public void Rebind(Act a)
	{
		if (capturing == a)
		{
			EndCapture();
			return;
		}
		release();
		capturing = a;
		held = 0;
		note = "Press the new keys. Esc keeps the old ones.";
		noteBad = false;
		base.ActiveControl = null;
		Build();
		Invalidate();
	}

	private void EndCapture()
	{
		if (capturing != null)
		{
			capturing = null;
			note = "";
			rebind();
			Build();
			Invalidate();
		}
	}

	private static int Mods(Keys k)
	{
		bool flag = ((Native.GetAsyncKeyState(91) | Native.GetAsyncKeyState(92)) & 0x8000) != 0;
		return (((k & Keys.Control) != 0) ? 2 : 0) | (((k & Keys.Alt) != 0) ? 1 : 0) | (((k & Keys.Shift) != 0) ? 4 : 0) | (flag ? 8 : 0);
	}

	protected override bool ProcessCmdKey(ref Message m, Keys k)
	{
		if (capturing != null)
		{
			Pressed(k);
			return true;
		}
		if (k == Keys.Escape)
		{
			Close();
			return true;
		}
		return base.ProcessCmdKey(ref m, k);
	}

	public void Pressed(Keys k)
	{
		Keys keys = k & Keys.KeyCode;
		int num = Mods(k);
		if (keys == Keys.Escape && num == 0)
		{
			EndCapture();
			return;
		}
		if (keys == Keys.ControlKey || keys == Keys.Menu || keys == Keys.ShiftKey || keys == Keys.LWin || keys == Keys.RWin)
		{
			held = num;
			Invalidate();
			return;
		}
		held = 0;
		if ((keys < Keys.F1 || keys > Keys.F24) && (num & -5) == 0)
		{
			note = "Add Ctrl, Alt or Win, so it can't fire while you type.";
			noteBad = true;
			Invalidate();
			return;
		}
		int hk = (num << 16) | (int)keys;
		Act a = capturing;
		Act act = Cfg.Acts.FirstOrDefault((Act x) => x != a && x.Hotkey == hk);
		if (act != null)
		{
			note = Cfg.Text(hk) + " is already used for \"" + act.Title + "\".";
			noteBad = true;
			Invalidate();
			return;
		}
		capturing = null;
		a.Hotkey = hk;
		Changed(a.Title + ": " + Cfg.Text(hk), false);
		if (taken(a))
		{
			note = "Another program already uses " + Cfg.Text(hk) + ". Pick different keys.";
			noteBad = true;
		}
	}

	protected override void OnKeyUp(KeyEventArgs e)
	{
		if (capturing != null)
		{
			held = Mods(e.Modifiers);
			Invalidate();
		}
		base.OnKeyUp(e);
	}

	protected override void Draw(Graphics g)
	{
		Ui.Face(g, new RectangleF(22f, 20f, 52f, 52f), 0.65, 0f, 0f);
		Ui.Text(g, "RenderGever", 24f, true, Ui.Ink, new RectangleF(88f, 16f, 300f, 34f));
		Ui.Text(g, "Click a hotkey to change it. They work while After Effects is in front.", 13f, false, Ui.Dim, new RectangleF(88f, 50f, W - 110f, 22f));
		using (Pen pen = new Pen(Ui.Rule))
		{
			for (int i = 0; i < Cfg.Acts.Length; i++)
			{
				g.DrawLine(pen, 22f, 92f + (float)i * 56f, W - 22f, 92f + (float)i * 56f);
				Row(g, Cfg.Acts[i], 92f + (float)i * 56f);
			}
			g.DrawLine(pen, 22f, RowsEnd, W - 22f, RowsEnd);
		}
		Ui.Text(g, note, 12.5f, false, noteBad ? Ui.Bad : Ui.Acc, new RectangleF(22f, RowsEnd + 9f, W - 220f, 20f));
		Switch(g, OptY, "Save the project without asking", "Off: it asks when there are unsaved changes", Cfg.AutoSave);
		Switch(g, OptY + 40f, "Sound when a render ends", "", Cfg.Sound);
		Switch(g, OptY + 80f, "Start with Windows", "", Setup.Autostart);
	}

	private void Row(Graphics g, Act a, float y)
	{
		bool flag = capturing == a;
		bool flag2 = !flag && a.Hotkey != 0 && taken(a);
		Ui.Text(g, a.Title, 14.5f, true, Ui.Ink, new RectangleF(22f, y + 8f, 300f, 21f));
		Ui.Text(g, flag2 ? "Another program already uses these keys" : a.Desc, 12f, false, flag2 ? Ui.Bad : Ui.Dim, new RectangleF(22f, y + 29f, 304f, 18f));
		RectangleF rectangleF = new RectangleF(330f, y + 10f, 210f, 36f);
		if ((Hover != null && Hover.R == rectangleF) || flag)
		{
			Ui.Fill(g, Ui.Raise, rectangleF, 12f);
		}
		using (GraphicsPath path = Ui.Round(rectangleF, 12f))
		{
			using (Pen pen = new Pen(flag ? Ui.Acc : (flag2 ? Ui.Bad : Ui.Edge), flag ? 1.6f : 1f))
			{
				g.DrawPath(pen, path);
			}
		}
		List<string> list = Cfg.Parts(flag ? (held << 16) : a.Hotkey);
		if (list.Count == 0)
		{
			Ui.Text(g, flag ? "Press keys..." : "No hotkey", 13f, flag, flag ? Ui.Acc : Ui.Dim, rectangleF, StringAlignment.Center);
			return;
		}
		float num = rectangleF.X + (rectangleF.Width - (list.Sum((string s) => Ui.Width(g, s, 12.5f, true) + 21f) - 5f)) / 2f;
		foreach (string item in list)
		{
			RectangleF r = new RectangleF(num, rectangleF.Y + 6f, Ui.Width(g, item, 12.5f, true) + 16f, 23f);
			Ui.Fill(g, Color.FromArgb(16, 16, 19), new RectangleF(r.X, r.Y + 2f, r.Width, r.Height), 9f);
			Ui.Fill(g, Ui.Hot, r, 9f);
			Ui.Text(g, item, 12.5f, true, flag ? Ui.Acc : Ui.Ink, r, StringAlignment.Center);
			num += r.Width + 5f;
		}
	}

	private void Switch(Graphics g, float y, string t, string d, bool on)
	{
		Ui.Text(g, t, 14f, false, Ui.Ink, new RectangleF(22f, y, 230f, 36f));
		if (d != "")
		{
			Ui.Text(g, d, 12f, false, Ui.Dim, new RectangleF(252f, y, W - 330f, 36f));
		}
		RectangleF r = new RectangleF(W - 64f, y + 7f, 42f, 22f);
		Ui.Fill(g, on ? Ui.Acc : Ui.Hot, r, 22f);
		Ui.Fill(g, on ? Ui.OnAcc : Ui.Dim, new RectangleF(on ? (r.Right - 19f) : (r.X + 3f), r.Y + 3f, 16f, 16f), 16f);
	}
}
