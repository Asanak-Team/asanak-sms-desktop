using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Threading;
using AsanakSmsPanel.Models;

namespace AsanakSmsPanel.Services
{
    public class SmsSchedulerService
    {
        private readonly AsanakApiClient _apiClient;
        private readonly StorageService _storageService;
        private readonly Func<AppState> _getState;
        private readonly Func<string> _getPassword;
        private readonly Action<string, bool, string, string> _logAction;
        private readonly DispatcherTimer _timer;
        private readonly HashSet<string> _runningIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public event EventHandler JobsChanged;

        public SmsSchedulerService(
            AsanakApiClient apiClient,
            StorageService storageService,
            Func<AppState> getState,
            Func<string> getPassword,
            Action<string, bool, string, string> logAction)
        {
            _apiClient = apiClient;
            _storageService = storageService;
            _getState = getState;
            _getPassword = getPassword;
            _logAction = logAction;

            _timer = new DispatcherTimer();
            _timer.Interval = TimeSpan.FromSeconds(5);
            _timer.Tick += OnTimerTick;
        }

        public void Start()
        {
            if (!_timer.IsEnabled)
            {
                _timer.Start();
            }
        }

        public void Stop()
        {
            if (_timer.IsEnabled)
            {
                _timer.Stop();
            }
        }

        private async void OnTimerTick(object sender, EventArgs e)
        {
            await CheckDueJobsAsync();
        }

        public async Task CheckDueJobsAsync()
        {
            AppState state = _getState();
            if (state == null || state.ScheduledJobs == null)
            {
                return;
            }

            DateTime now = DateTime.Now;
            List<ScheduledSmsJob> dueJobs = new List<ScheduledSmsJob>();
            for (int i = 0; i < state.ScheduledJobs.Count; i++)
            {
                ScheduledSmsJob job = state.ScheduledJobs[i];
                if (job.Status == "Pending" && job.ScheduledAtLocal <= now && !_runningIds.Contains(job.Id))
                {
                    dueJobs.Add(job);
                }
            }

            for (int i = 0; i < dueJobs.Count; i++)
            {
                await ExecuteJobAsync(dueJobs[i]);
            }
        }

        public async Task ExecuteJobAsync(ScheduledSmsJob job)
        {
            if (job == null || _runningIds.Contains(job.Id))
            {
                return;
            }

            AppState state = _getState();
            if (state == null)
            {
                return;
            }

            string password = _getPassword();
            if (string.IsNullOrWhiteSpace(state.Username) || string.IsNullOrWhiteSpace(password))
            {
                job.Status = "Failed";
                job.ResultSummary = "نام کاربری یا رمز عبور وب‌سروس وارد نشده است.";
                _storageService.SaveState(state);
                RaiseJobsChanged();
                return;
            }

            _runningIds.Add(job.Id);
            job.Status = "Running";
            job.ResultSummary = "در حال ارسال به وب‌سروس...";
            RaiseJobsChanged();

            try
            {
                int? blacklist = job.BlacklistMode == 0 || job.BlacklistMode == 1 ? (int?)job.BlacklistMode : null;
                AsanakApiResult<List<long>> res = await _apiClient.SendSmsAsync(
                    state.BaseUrl,
                    state.Username,
                    password,
                    job.Source,
                    job.Destinations,
                    job.Message,
                    blacklist);

                if (res.IsSuccess)
                {
                    job.Status = "Sent";
                    job.MessageIds = res.Data != null && res.Data.Count > 0
                        ? string.Join(", ", res.Data)
                        : "-";
                    job.ResultSummary = string.Format("ارسال موفق ({0})", PersianUtils.FormatPersianDateTimeWithSeconds(DateTime.Now));
                    if (_logAction != null)
                    {
                        _logAction(job.TypeLabel, true,
                            string.Format("ارسال زماندار [{0}] به {1} شماره انجام شد. شناسه: {2}", job.Id, job.DestinationCount, job.MessageIds),
                            res.RawJson);
                    }
                }
                else
                {
                    job.Status = "Failed";
                    job.ResultSummary = res.GetFriendlyMessage();
                    if (_logAction != null)
                    {
                        _logAction(job.TypeLabel, false,
                            string.Format("خطا در ارسال زماندار [{0}]: {1}", job.Id, job.ResultSummary),
                            res.RawJson);
                    }
                }
            }
            catch (Exception ex)
            {
                job.Status = "Failed";
                job.ResultSummary = "خطای غیرمنتظره: " + ex.Message;
            }
            finally
            {
                _runningIds.Remove(job.Id);
                _storageService.SaveState(state);
                RaiseJobsChanged();
            }
        }

        private void RaiseJobsChanged()
        {
            EventHandler handler = JobsChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }
    }
}
