using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;

namespace WinAuth
{
	public enum UrlResolveError
	{
		None = 0,
		InvalidUriFormat,
		UnsupportedScheme,
		UnsupportedHost,
		DisallowedParameter,
		AllowedRootsNotConfigured,
		PathOutsideAllowedRoots,
		InvalidFileExtension,
		InvalidPathCharacters,
		ConfigFileNotFound
	}

	public sealed class UrlSchemeConfig
	{
		public List<string> AllowedRoots { get; set; } = new List<string>();
		public string DefaultRoot { get; set; }
	}

	public interface IUrlSchemeRegistryProvider
	{
		bool KeyExists();
		string ReadCommandValue();
		void WriteProtocolRegistration(string exePath);
		void DeleteProtocolRegistration();
	}

	public sealed class HkcuUrlSchemeRegistryProvider : IUrlSchemeRegistryProvider
	{
		private readonly string _registryKeyPath;

		public HkcuUrlSchemeRegistryProvider(string registryKeyPath = UrlSchemeManager.RegistryKeyPath)
		{
			_registryKeyPath = registryKeyPath;
		}

		public bool KeyExists()
		{
			using (RegistryKey key = Registry.CurrentUser.OpenSubKey(_registryKeyPath, false))
			{
				return key != null;
			}
		}

		public string ReadCommandValue()
		{
			using (RegistryKey cmdKey = Registry.CurrentUser.OpenSubKey(_registryKeyPath + @"\shell\open\command", false))
			{
				return cmdKey != null ? cmdKey.GetValue(string.Empty, null) as string : null;
			}
		}

		public void WriteProtocolRegistration(string exePath)
		{
			using (RegistryKey rootKey = Registry.CurrentUser.CreateSubKey(_registryKeyPath))
			{
				rootKey.SetValue(string.Empty, "URL:WinAuth (ja-JP) Protocol", RegistryValueKind.String);
				rootKey.SetValue("URL Protocol", string.Empty, RegistryValueKind.String);
				using (RegistryKey iconKey = rootKey.CreateSubKey("DefaultIcon"))
				{
					iconKey.SetValue(string.Empty, "\"" + exePath + "\",0", RegistryValueKind.String);
				}
				using (RegistryKey cmdKey = rootKey.CreateSubKey(@"shell\open\command"))
				{
					cmdKey.SetValue(string.Empty, "\"" + exePath + "\" \"%1\"", RegistryValueKind.String);
				}
			}
		}

		public void DeleteProtocolRegistration()
		{
			Registry.CurrentUser.DeleteSubKeyTree(_registryKeyPath, false);
		}
	}

	public static class UrlSchemeManager
	{
		public const string SchemeName = "winauth-ja-jp";
		public const string RegistryKeyPath = @"Software\Classes\winauth-ja-jp";
		public const string ConfigFileName = "winauth-url.json";
		public const string AllowedRootsEnvVar = "WINAUTH_ALLOWED_ROOTS";
		public const string DefaultAllowedRootTemplate = @"%APPDATA%\" + WinAuthMain.APPLICATION_NAME;
		private const int MaxConfigJsonBytes = 64 * 1024;
		private const int MaxNotifyIconTextLength = 63;

		private static readonly HashSet<string> ReservedDeviceNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
		{
			"CON", "PRN", "AUX", "NUL",
			"COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
			"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
		};

		internal static IUrlSchemeRegistryProvider RegistryProvider { get; set; } = new HkcuUrlSchemeRegistryProvider();

		public static bool IsUrlSchemeCandidate(string arg)
		{
			if (string.IsNullOrWhiteSpace(arg))
			{
				return false;
			}
			string trimmed = arg.Trim();
			return trimmed.StartsWith(SchemeName + ":", StringComparison.OrdinalIgnoreCase)
				|| trimmed.StartsWith("winauth_ja-jp:", StringComparison.OrdinalIgnoreCase);
		}

		public static string BuildExpectedCommand(string exePath)
		{
			return "\"" + exePath + "\" \"%1\"";
		}

		public static bool IsRegistered(string currentExePath = null)
		{
			try
			{
				string exePath = currentExePath ?? GetCurrentExecutablePath();
				string cmd = RegistryProvider.ReadCommandValue();
				if (string.IsNullOrWhiteSpace(cmd) || string.IsNullOrWhiteSpace(exePath))
				{
					return false;
				}
				return string.Equals(cmd.Trim(), BuildExpectedCommand(Path.GetFullPath(exePath)), StringComparison.OrdinalIgnoreCase);
			}
			catch (Exception)
			{
				return false;
			}
		}

		public static string GetUrlConfigFilePath(string currentExePath = null)
		{
			string dir = ResolveUrlConfigDirectory(currentExePath);
			if (string.IsNullOrWhiteSpace(dir))
			{
				throw new InvalidOperationException("Application directory could not be determined.");
			}
			return Path.Combine(dir, ConfigFileName);
		}

		private static string ResolveUrlConfigDirectory(string currentExePath = null)
		{
			if (!string.IsNullOrWhiteSpace(currentExePath))
			{
				return Path.GetDirectoryName(Path.GetFullPath(currentExePath));
			}

			string processExe = GetCurrentExecutablePath();
			if (!string.IsNullOrWhiteSpace(processExe)
				&& string.Equals(Path.GetFileName(processExe), "WinAuth.exe", StringComparison.OrdinalIgnoreCase))
			{
				string exeDir = Path.GetDirectoryName(Path.GetFullPath(processExe));
				if (!string.IsNullOrWhiteSpace(exeDir))
				{
					return exeDir;
				}
			}

			return AppContext.BaseDirectory;
		}

		public static string BuildDefaultUrlConfigJson()
		{
			var defaultConfig = new UrlSchemeConfig
			{
				AllowedRoots = new List<string> { DefaultAllowedRootTemplate },
				DefaultRoot = DefaultAllowedRootTemplate
			};
			var options = new JsonSerializerOptions
			{
				WriteIndented = true
			};
			return JsonSerializer.Serialize(defaultConfig, options) + Environment.NewLine;
		}

		public static bool EnsureDefaultUrlConfigFile(string currentExePath = null)
		{
			string jsonPath = GetUrlConfigFilePath(currentExePath);
			if (Directory.Exists(jsonPath))
			{
				throw new IOException("A directory with the same name as winauth-url.json already exists.");
			}
			if (File.Exists(jsonPath))
			{
				return false;
			}

			string parentDir = Path.GetDirectoryName(jsonPath);
			if (!string.IsNullOrWhiteSpace(parentDir) && !Directory.Exists(parentDir))
			{
				Directory.CreateDirectory(parentDir);
			}

			byte[] contentBytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
				.GetBytes(BuildDefaultUrlConfigJson());

			try
			{
				using (var fs = new FileStream(jsonPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
				{
					fs.Write(contentBytes, 0, contentBytes.Length);
					fs.Flush(flushToDisk: true);
				}
				return true;
			}
			catch (IOException) when (File.Exists(jsonPath))
			{
				return false;
			}
		}

		public static bool DeleteUrlConfigFile(string currentExePath = null)
		{
			string jsonPath = GetUrlConfigFilePath(currentExePath);
			if (Directory.Exists(jsonPath))
			{
				throw new IOException("Cannot delete winauth-url.json because a directory exists at the target path.");
			}
			if (!File.Exists(jsonPath))
			{
				return false;
			}

			File.Delete(jsonPath);
			return true;
		}

		public static void Register(string currentExePath = null, bool ensureUrlConfig = true)
		{
			string exePath = currentExePath ?? GetCurrentExecutablePath();
			if (string.IsNullOrWhiteSpace(exePath))
			{
				throw new InvalidOperationException("Executable path could not be determined.");
			}
			string fullExePath = Path.GetFullPath(exePath);
			if (fullExePath.IndexOf('"') >= 0)
			{
				throw new ArgumentException("Executable path contains invalid quote characters.");
			}

			bool createdNewConfig = false;
			if (ensureUrlConfig)
			{
				createdNewConfig = EnsureDefaultUrlConfigFile(fullExePath);
			}

			try
			{
				RegistryProvider.WriteProtocolRegistration(fullExePath);
			}
			catch
			{
				if (createdNewConfig)
				{
					try
					{
						DeleteUrlConfigFile(fullExePath);
					}
					catch (Exception)
					{
					}
				}
				throw;
			}
		}

		public static void Unregister(string currentExePath = null, bool deleteUrlConfig = true)
		{
			Exception registryException = null;
			try
			{
				RegistryProvider.DeleteProtocolRegistration();
			}
			catch (Exception ex)
			{
				registryException = ex;
			}

			Exception fileException = null;
			if (deleteUrlConfig)
			{
				try
				{
					DeleteUrlConfigFile(currentExePath);
				}
				catch (Exception ex)
				{
					fileException = ex;
				}
			}

			if (registryException != null && fileException != null)
			{
				throw new AggregateException(registryException, fileException);
			}
			if (registryException != null)
			{
				ExceptionDispatchInfo.Capture(registryException).Throw();
			}
			if (fileException != null)
			{
				ExceptionDispatchInfo.Capture(fileException).Throw();
			}
		}

		public static bool RepairRegistrationIfStale(string currentExePath = null)
		{
			try
			{
				if (!RegistryProvider.KeyExists())
				{
					return false;
				}
				string exePath = currentExePath ?? GetCurrentExecutablePath();
				if (string.IsNullOrWhiteSpace(exePath)
					|| !string.Equals(Path.GetFileName(exePath), "WinAuth.exe", StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
				string cmd = RegistryProvider.ReadCommandValue();
				if (string.IsNullOrWhiteSpace(cmd))
				{
					return false;
				}
				string expected = BuildExpectedCommand(Path.GetFullPath(exePath));
				if (string.Equals(cmd.Trim(), expected, StringComparison.OrdinalIgnoreCase))
				{
					return false;
				}
				string registeredExe = ExtractExecutableFromCommand(cmd);
				if (!string.IsNullOrEmpty(registeredExe) && !File.Exists(registeredExe))
				{
					Register(exePath, ensureUrlConfig: false);
					return true;
				}
			}
			catch (Exception)
			{
				return false;
			}
			return false;
		}
		private static string ExtractExecutableFromCommand(string command)
		{
			string trimmed = command.Trim();
			if (trimmed.StartsWith("\"", StringComparison.Ordinal))
			{
				int endQuote = trimmed.IndexOf('"', 1);
				if (endQuote > 1)
				{
					return trimmed.Substring(1, endQuote - 1);
				}
			}
			return null;
		}

		public static UrlSchemeConfig LoadUrlConfig(string baseDirectory = null)
		{
			var result = new UrlSchemeConfig();
			string envRoots = Environment.GetEnvironmentVariable(AllowedRootsEnvVar);
			if (!string.IsNullOrWhiteSpace(envRoots))
			{
				foreach (string part in envRoots.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
				{
					string expanded = ExpandAndTrim(part);
					if (!string.IsNullOrEmpty(expanded))
					{
						result.AllowedRoots.Add(expanded);
					}
				}
			}

			string dir = string.IsNullOrEmpty(baseDirectory) ? ResolveUrlConfigDirectory() : baseDirectory;
			if (!string.IsNullOrEmpty(dir))
			{
				try
				{
					string jsonPath = Path.Combine(dir, ConfigFileName);
					if (File.Exists(jsonPath))
					{
						using (var fs = new FileStream(jsonPath, FileMode.Open, FileAccess.Read, FileShare.Read))
						{
							if (fs.Length <= MaxConfigJsonBytes)
							{
								using (var sr = new StreamReader(fs, Encoding.UTF8))
								{
									string json = sr.ReadToEnd();
									var options = new JsonSerializerOptions
									{
										PropertyNameCaseInsensitive = true,
										ReadCommentHandling = JsonCommentHandling.Skip,
										AllowTrailingCommas = true
									};
									var fileCfg = JsonSerializer.Deserialize<UrlSchemeConfig>(json, options);
									if (fileCfg != null)
									{
										if (fileCfg.AllowedRoots != null)
										{
											foreach (string root in fileCfg.AllowedRoots)
											{
												string expanded = ExpandAndTrim(root);
												if (!string.IsNullOrEmpty(expanded))
												{
													result.AllowedRoots.Add(expanded);
												}
											}
										}
										if (!string.IsNullOrWhiteSpace(fileCfg.DefaultRoot))
										{
											result.DefaultRoot = ExpandAndTrim(fileCfg.DefaultRoot);
										}
									}
								}
							}
						}
					}
				}
				catch (Exception)
				{
					// Fail closed on malformed or unreadable winauth-url.json
				}
			}
			return result;
		}

		public static bool TryResolveConfigPath(
			string rawUri,
			UrlSchemeConfig urlConfig,
			out string resolvedConfigPath,
			out bool isDefaultOpen,
			out UrlResolveError error)
		{
			resolvedConfigPath = null;
			isDefaultOpen = false;
			error = UrlResolveError.None;

			if (string.IsNullOrWhiteSpace(rawUri))
			{
				error = UrlResolveError.InvalidUriFormat;
				return false;
			}
			string trimmedUri = rawUri.Trim();
			if (trimmedUri.StartsWith("winauth_ja-jp:", StringComparison.OrdinalIgnoreCase))
			{
				error = UrlResolveError.UnsupportedScheme;
				return false;
			}

			Uri uri;
			if (!Uri.TryCreate(trimmedUri, UriKind.Absolute, out uri))
			{
				error = UrlResolveError.InvalidUriFormat;
				return false;
			}
			if (!string.Equals(uri.Scheme, SchemeName, StringComparison.OrdinalIgnoreCase))
			{
				error = UrlResolveError.UnsupportedScheme;
				return false;
			}
			if (!string.Equals(uri.Host, "open", StringComparison.OrdinalIgnoreCase))
			{
				error = UrlResolveError.UnsupportedHost;
				return false;
			}

			Dictionary<string, string> queryParams;
			if (!TryParseQuerySingleDecode(uri.Query, out queryParams))
			{
				error = UrlResolveError.InvalidUriFormat;
				return false;
			}

			foreach (string key in queryParams.Keys)
			{
				if (!string.Equals(key, "target", StringComparison.OrdinalIgnoreCase)
					&& !string.Equals(key, "config", StringComparison.OrdinalIgnoreCase))
				{
					error = UrlResolveError.DisallowedParameter;
					return false;
				}
			}

			string pathSegment = Uri.UnescapeDataString(uri.AbsolutePath ?? string.Empty).Trim('/');
			string targetParam;
			queryParams.TryGetValue("target", out targetParam);
			string configParam;
			queryParams.TryGetValue("config", out configParam);

			if (string.IsNullOrEmpty(pathSegment)
				&& string.IsNullOrEmpty(targetParam)
				&& string.IsNullOrEmpty(configParam))
			{
				isDefaultOpen = true;
				return true;
			}

			List<string> normalizedRoots = NormalizeAllowedRoots(urlConfig);
			if (normalizedRoots.Count == 0)
			{
				error = UrlResolveError.AllowedRootsNotConfigured;
				return false;
			}

			string candidateRaw;
			if (!string.IsNullOrEmpty(configParam))
			{
				if (!string.IsNullOrEmpty(pathSegment) || !string.IsNullOrEmpty(targetParam))
				{
					error = UrlResolveError.DisallowedParameter;
					return false;
				}
				candidateRaw = configParam;
			}
			else
			{
				string rel = !string.IsNullOrEmpty(targetParam) ? targetParam : pathSegment;
				if (!string.IsNullOrEmpty(targetParam) && !string.IsNullOrEmpty(pathSegment))
				{
					error = UrlResolveError.DisallowedParameter;
					return false;
				}
				if (ContainsForbiddenPathSyntax(rel, allowRooted: false))
				{
					error = UrlResolveError.InvalidPathCharacters;
					return false;
				}
				string baseRoot = DetermineDefaultBaseRoot(urlConfig, normalizedRoots);
				string normalizedRel = rel.Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
				if (!normalizedRel.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
				{
					normalizedRel = Path.Combine(normalizedRel, WinAuthHelper.DEFAULT_AUTHENTICATOR_FILE_NAME);
				}
				candidateRaw = Path.Combine(baseRoot, normalizedRel);
			}
			if (ContainsForbiddenPathSyntax(candidateRaw, allowRooted: true))
			{
				error = UrlResolveError.InvalidPathCharacters;
				return false;
			}

			string fullCandidate;
			try
			{
				fullCandidate = Path.GetFullPath(candidateRaw);
			}
			catch (Exception)
			{
				error = UrlResolveError.InvalidPathCharacters;
				return false;
			}

			if (!string.Equals(Path.GetExtension(fullCandidate), ".xml", StringComparison.OrdinalIgnoreCase))
			{
				error = UrlResolveError.InvalidFileExtension;
				return false;
			}

			string fileNameWithoutExt = Path.GetFileNameWithoutExtension(fullCandidate);
			if (string.IsNullOrWhiteSpace(fileNameWithoutExt) || ReservedDeviceNames.Contains(fileNameWithoutExt))
			{
				error = UrlResolveError.InvalidPathCharacters;
				return false;
			}

			// File.Exists (SMB通信発生) より前に AllowedRoots 前方一致を検証して NTLM 漏洩を防止
			bool isAllowed = normalizedRoots.Any(rootWithSep =>
				fullCandidate.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase));
			if (!isAllowed)
			{
				error = UrlResolveError.PathOutsideAllowedRoots;
				return false;
			}

			if (!File.Exists(fullCandidate))
			{
				error = UrlResolveError.ConfigFileNotFound;
				return false;
			}

			resolvedConfigPath = fullCandidate;
			return true;
		}

		public static string GetProfileDisplayName(string configPath)
		{
			if (string.IsNullOrWhiteSpace(configPath))
			{
				return null;
			}
			string fullPath = Path.GetFullPath(configPath);
			string defaultDir = Path.Combine(
				Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
				WinAuthMain.APPLICATION_NAME);
			string defaultConfig = Path.GetFullPath(Path.Combine(defaultDir, WinAuthHelper.DEFAULT_AUTHENTICATOR_FILE_NAME));
			string portableConfig = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, WinAuthHelper.DEFAULT_AUTHENTICATOR_FILE_NAME));

			if (string.Equals(fullPath, defaultConfig, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(fullPath, portableConfig, StringComparison.OrdinalIgnoreCase))
			{
				return null;
			}

			string fileName = Path.GetFileName(fullPath);
			if (string.Equals(fileName, WinAuthHelper.DEFAULT_AUTHENTICATOR_FILE_NAME, StringComparison.OrdinalIgnoreCase))
			{
				string parentName = Path.GetFileName(Path.TrimEndingDirectorySeparator(Path.GetDirectoryName(fullPath) ?? string.Empty));
				if (!string.IsNullOrWhiteSpace(parentName))
				{
					return parentName;
				}
			}
			return Path.GetFileNameWithoutExtension(fullPath);
		}

		public static string BuildWindowTitle(string configPath)
		{
			string profile = GetProfileDisplayName(configPath);
			return string.IsNullOrWhiteSpace(profile)
				? WinAuthMain.APPLICATION_TITLE
				: string.Format("{0} - [{1}]", WinAuthMain.APPLICATION_TITLE, profile);
		}

		public static string FormatTrayTooltip(string title)
		{
			if (string.IsNullOrEmpty(title))
			{
				return WinAuthMain.APPLICATION_TITLE;
			}
			return title.Length <= MaxNotifyIconTextLength
				? title
				: title.Substring(0, MaxNotifyIconTextLength - 3) + "...";
		}

		private static string GetCurrentExecutablePath()
		{
			return Environment.ProcessPath ?? System.Windows.Forms.Application.ExecutablePath;
		}

		private static string ExpandAndTrim(string value)
		{
			return string.IsNullOrWhiteSpace(value) ? null : Environment.ExpandEnvironmentVariables(value.Trim());
		}

		private static List<string> NormalizeAllowedRoots(UrlSchemeConfig cfg)
		{
			var list = new List<string>();
			if (cfg == null || cfg.AllowedRoots == null)
			{
				return list;
			}
			foreach (string raw in cfg.AllowedRoots)
			{
				if (string.IsNullOrWhiteSpace(raw) || ContainsForbiddenPathSyntax(raw, allowRooted: true))
				{
					continue;
				}
				try
				{
					string full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raw)) + Path.DirectorySeparatorChar;
					if (!list.Contains(full, StringComparer.OrdinalIgnoreCase))
					{
						list.Add(full);
					}
				}
				catch (Exception) { }
			}
			return list;
		}

		private static string DetermineDefaultBaseRoot(UrlSchemeConfig cfg, List<string> normalizedRoots)
		{
			if (cfg != null && !string.IsNullOrWhiteSpace(cfg.DefaultRoot))
			{
				try
				{
					string fullDefault = Path.TrimEndingDirectorySeparator(Path.GetFullPath(cfg.DefaultRoot)) + Path.DirectorySeparatorChar;
					if (normalizedRoots.Any(r => fullDefault.StartsWith(r, StringComparison.OrdinalIgnoreCase)))
					{
						return fullDefault;
					}
				}
				catch (Exception) { }
			}
			return normalizedRoots[0];
		}

		private static bool ContainsForbiddenPathSyntax(string path, bool allowRooted)
		{
			if (string.IsNullOrWhiteSpace(path))
			{
				return true;
			}
			foreach (char c in path)
			{
				if (char.IsControl(c) || c == '\0' || c == '"' || c == '<' || c == '>' || c == '|' || c == '?' || c == '*')
				{
					return true;
				}
			}
			if (path.StartsWith(@"\\?\", StringComparison.Ordinal)
				|| path.StartsWith(@"\\.\", StringComparison.Ordinal)
				|| path.StartsWith(@"\??\", StringComparison.Ordinal)
				|| path.StartsWith("//?/", StringComparison.Ordinal)
				|| path.StartsWith("//./", StringComparison.Ordinal))
			{
				return true;
			}
			int firstColon = path.IndexOf(':');
			if (firstColon >= 0)
			{
				bool validDriveColon = allowRooted
					&& firstColon == 1
					&& char.IsLetter(path[0])
					&& path.IndexOf(':', 2) < 0;
				if (!validDriveColon)
				{
					return true;
				}
			}
			return !allowRooted && Path.IsPathRooted(path);
		}

		private static bool TryParseQuerySingleDecode(string query, out Dictionary<string, string> result)
		{
			result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
			if (string.IsNullOrEmpty(query) || query == "?")
			{
				return true;
			}
			string trimmed = query.StartsWith("?", StringComparison.Ordinal) ? query.Substring(1) : query;
			foreach (string pair in trimmed.Split(new[] { '&' }, StringSplitOptions.RemoveEmptyEntries))
			{
				int eq = pair.IndexOf('=');
				if (eq <= 0)
				{
					return false;
				}
				string key = Uri.UnescapeDataString(pair.Substring(0, eq));
				string val = Uri.UnescapeDataString(pair.Substring(eq + 1));
				if (result.ContainsKey(key))
				{
					return false;
				}
				result[key] = val;
			}
			return true;
		}
	}
}
