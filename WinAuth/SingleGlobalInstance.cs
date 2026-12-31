/*
 * Copyright (C) 2013 Colin Mackie.
 * This software is distributed under the terms of the GNU General Public License.
 *
 * This program is free software: you can redistribute it and/or modify
 * it under the terms of the GNU General Public License as published by
 * the Free Software Foundation, either version 3 of the License, or
 * (at your option) any later version.
 *
 * This program is distributed in the hope that it will be useful,
 * but WITHOUT ANY WARRANTY; without even the implied warranty of
 * MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 * GNU General Public License for more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;

namespace WinAuth
{
	/// <summary>
	/// Class instance that creates a global mutex so we can ensure only one copy of application
	/// runs at a time per configuration file scope.
	/// 
	/// http://stackoverflow.com/questions/229565/what-is-a-good-pattern-for-using-a-global-mutex-in-c/229567
	/// 
	/// </summary>
	public class SingleGlobalInstance : IDisposable
	{
		public bool HasHandle { get; set; }
		public string ScopeHash { get; private set; }

		private Mutex _mutex;

		public static string ComputeConfigScopeHash(string configFilePath)
		{
			if (string.IsNullOrWhiteSpace(configFilePath))
			{
				return "DEFAULT";
			}
			string normalized = Path.GetFullPath(configFilePath).Trim().ToLowerInvariant();
			byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalized));
			return Convert.ToHexString(hash, 0, 8);
		}

		public static string BuildActivateMessageName(string scopeHash)
		{
			return "WinAuth.Activate." + (string.IsNullOrWhiteSpace(scopeHash) ? "DEFAULT" : scopeHash);
		}

		private void InitMutex(string scopeHash)
		{
			HasHandle = false;
			ScopeHash = string.IsNullOrWhiteSpace(scopeHash) ? null : scopeHash;

			string appGuid = ((GuidAttribute)Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(GuidAttribute), false).GetValue(0)).Value.ToString();
			var currentUser = WindowsIdentity.GetCurrent().User;
			string userGuid = currentUser != null ? currentUser.Value : "Current";
			// Use Local\ scope instead of Global\ and grant ACL only to current user (VULN-13)
			string mutexId = string.IsNullOrEmpty(ScopeHash)
				? string.Format("Local\\{{{0}}}-{{{1}}}", userGuid, appGuid)
				: string.Format("Local\\{{{0}}}-{{{1}}}-{2}", userGuid, appGuid, ScopeHash);
			_mutex = new Mutex(false, mutexId);

			if (currentUser != null)
			{
				var allowUserRule = new MutexAccessRule(currentUser, MutexRights.FullControl, AccessControlType.Allow);
				var securitySettings = new MutexSecurity();
				securitySettings.AddAccessRule(allowUserRule);
				_mutex.SetAccessControl(securitySettings);
			}
		}

		public SingleGlobalInstance(int timeOut = Timeout.Infinite, string scopeHash = null)
		{
			InitMutex(scopeHash);
			try
			{
				HasHandle = _mutex.WaitOne(timeOut, false);
				if (HasHandle == false)
				{
					throw new TimeoutException("Timeout waiting for exclusive access on SingleInstance");
				}
			}
			catch (AbandonedMutexException)
			{
				HasHandle = true;
			}
		}

		public void Dispose()
		{
			if (_mutex != null)
			{
				if (HasHandle)
				{
					_mutex.ReleaseMutex();
				}
#if NETFX_4
				_mutex.Dispose();
#endif
			}
		}
	}
}
