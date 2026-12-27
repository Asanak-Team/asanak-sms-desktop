using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;
using AsanakSmsPanel.Models;

namespace AsanakSmsPanel.Services
{
    public class StorageService
    {
        private readonly string _storageDir;
        private readonly string _stateFilePath;
        private readonly object _syncRoot = new object();

        public string StateFilePath
        {
            get { return _stateFilePath; }
        }

        public StorageService()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            _storageDir = Path.Combine(appData, "AsanakSmsPanel");
            _stateFilePath = Path.Combine(_storageDir, "state.json");
        }

        public AppState LoadState()
        {
            lock (_syncRoot)
            {
                try
                {
                    if (!File.Exists(_stateFilePath))
                    {
                        return new AppState();
                    }
                    string json = File.ReadAllText(_stateFilePath, Encoding.UTF8);
                    if (string.IsNullOrWhiteSpace(json))
                    {
                        return new AppState();
                    }

                    JavaScriptSerializer serializer = CreateSerializer();
                    AppState loaded = serializer.Deserialize<AppState>(json);
                    if (loaded == null)
                    {
                        return new AppState();
                    }
                    if (loaded.P2pRows == null) loaded.P2pRows = new System.Collections.Generic.List<P2pMessageRow>();
                    if (loaded.TemplateParameters == null) loaded.TemplateParameters = new System.Collections.Generic.List<string>();
                    if (loaded.CachedTemplates == null) loaded.CachedTemplates = new System.Collections.Generic.List<TemplateListItem>();
                    if (loaded.ScheduledJobs == null) loaded.ScheduledJobs = new System.Collections.Generic.List<ScheduledSmsJob>();
                    if (loaded.Logs == null) loaded.Logs = new System.Collections.Generic.List<SmsLogEntry>();
                    if (string.IsNullOrWhiteSpace(loaded.BaseUrl)) loaded.BaseUrl = "https://sms.asanak.ir/webservice";
                    return loaded;
                }
                catch
                {
                    return new AppState();
                }
            }
        }

        public void SaveState(AppState state)
        {
            if (state == null)
            {
                return;
            }
            lock (_syncRoot)
            {
                try
                {
                    if (!Directory.Exists(_storageDir))
                    {
                        Directory.CreateDirectory(_storageDir);
                    }
                    if (state.Logs != null && state.Logs.Count > 250)
                    {
                        state.Logs = state.Logs.GetRange(0, 250);
                    }

                    JavaScriptSerializer serializer = CreateSerializer();
                    string json = serializer.Serialize(state);
                    string tempPath = _stateFilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    File.WriteAllText(tempPath, json, Encoding.UTF8);
                    if (File.Exists(_stateFilePath))
                    {
                        // Replace in one filesystem operation so a failed save
                        // cannot leave the user with no state file.
                        try
                        {
                            File.Replace(tempPath, _stateFilePath, null);
                        }
                        catch (PlatformNotSupportedException)
                        {
                            File.Copy(tempPath, _stateFilePath, true);
                            File.Delete(tempPath);
                        }
                    }
                    else
                    {
                        File.Move(tempPath, _stateFilePath);
                    }
                }
                catch
                {
                    // Avoid crashing UI on transient file lock. Remove an
                    // incomplete temp file so the next save can retry cleanly.
                    try
                    {
                        string[] tempFiles = Directory.GetFiles(_storageDir, "state.json.*.tmp");
                        for (int i = 0; i < tempFiles.Length; i++) File.Delete(tempFiles[i]);
                    }
                    catch { }
                }
            }
        }

        public static string EncryptPassword(string plainPassword)
        {
            if (string.IsNullOrEmpty(plainPassword))
            {
                return string.Empty;
            }
            try
            {
                byte[] bytes = Encoding.UTF8.GetBytes(plainPassword);
                byte[] protectedBytes = ProtectedData.Protect(bytes, null, DataProtectionScope.CurrentUser);
                return "DPAPI:" + Convert.ToBase64String(protectedBytes);
            }
            catch
            {
                return "B64:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(plainPassword));
            }
        }

        public static string DecryptPassword(string encrypted)
        {
            if (string.IsNullOrEmpty(encrypted))
            {
                return string.Empty;
            }
            try
            {
                if (encrypted.StartsWith("DPAPI:", StringComparison.Ordinal))
                {
                    byte[] protectedBytes = Convert.FromBase64String(encrypted.Substring(6));
                    byte[] plainBytes = ProtectedData.Unprotect(protectedBytes, null, DataProtectionScope.CurrentUser);
                    return Encoding.UTF8.GetString(plainBytes);
                }
                if (encrypted.StartsWith("B64:", StringComparison.Ordinal))
                {
                    byte[] plainBytes = Convert.FromBase64String(encrypted.Substring(4));
                    return Encoding.UTF8.GetString(plainBytes);
                }
                return encrypted;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static JavaScriptSerializer CreateSerializer()
        {
            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            return serializer;
        }
    }
}
