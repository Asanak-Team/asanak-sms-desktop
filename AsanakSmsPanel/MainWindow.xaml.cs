using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;
using System.Windows.Threading;
using Microsoft.Win32;
using AsanakSmsPanel.Models;
using AsanakSmsPanel.Services;

namespace AsanakSmsPanel
{
    public partial class MainWindow : Window
    {
        private readonly StorageService _storageService;
        private readonly AsanakApiClient _apiClient;
        private readonly SmsSchedulerService _schedulerService;
        private readonly DispatcherTimer _saveDebounceTimer;

        private AppState _state;
        private bool _isLoadingUi;
        private bool _isPasswordVisible;
        private string _lastCopyableResult;

        private readonly ObservableCollection<P2pMessageRow> _p2pRows = new ObservableCollection<P2pMessageRow>();
        private readonly ObservableCollection<ScheduledSmsJob> _scheduledJobs = new ObservableCollection<ScheduledSmsJob>();
        private readonly ObservableCollection<TemplateListItem> _allTemplates = new ObservableCollection<TemplateListItem>();
        private readonly ObservableCollection<TemplateListItem> _filteredTemplates = new ObservableCollection<TemplateListItem>();
        private readonly ObservableCollection<TemplateBatchRow> _templateBatchRows = new ObservableCollection<TemplateBatchRow>();
        private readonly ObservableCollection<SmsLogEntry> _logs = new ObservableCollection<SmsLogEntry>();
        private readonly List<TextBox> _templateParamBoxes = new List<TextBox>();

        public MainWindow()
        {
            _isLoadingUi = true;
            _storageService = new StorageService();
            _apiClient = new AsanakApiClient();
            _state = _storageService.LoadState();

            _saveDebounceTimer = new DispatcherTimer();
            _saveDebounceTimer.Interval = TimeSpan.FromMilliseconds(500);
            _saveDebounceTimer.Tick += SaveDebounceTimer_Tick;

            InitializeComponent();

            _schedulerService = new SmsSchedulerService(
                _apiClient,
                _storageService,
                GetCurrentState,
                GetCurrentPassword,
                AddLog);
            _schedulerService.JobsChanged += SchedulerService_JobsChanged;

            P2pGrid.ItemsSource = _p2pRows;
            SchedQueueGrid1.ItemsSource = _scheduledJobs;
            SchedQueueGrid2.ItemsSource = _scheduledJobs;
            TemplatesGrid.ItemsSource = _filteredTemplates;
            TemplateSelectorCombo.ItemsSource = _allTemplates;
            TemplateBatchGrid.ItemsSource = _templateBatchRows;
            LogsGrid.ItemsSource = _logs;

            LoadStateIntoUi();
            _schedulerService.Start();
            Loaded += MainWindow_Loaded;
        }

        private async void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            await _schedulerService.CheckDueJobsAsync();
        }

        private AppState GetCurrentState()
        {
            return _state;
        }

        private string GetCurrentPassword()
        {
            if (_isPasswordVisible)
            {
                return SettingsPasswordVisibleBox.Text ?? string.Empty;
            }
            return SettingsPasswordBox.Password ?? string.Empty;
        }

        // ==================== STATE LOAD / SAVE ====================

        private void LoadStateIntoUi()
        {
            _isLoadingUi = true;
            try
            {
                SettingsBaseUrlBox.Text = string.IsNullOrWhiteSpace(_state.BaseUrl)
                    ? "https://sms.asanak.ir/webservice"
                    : _state.BaseUrl;
                SettingsUsernameBox.Text = _state.Username ?? string.Empty;
                string plainPass = StorageService.DecryptPassword(_state.EncryptedPassword);
                SettingsPasswordBox.Password = plainPass;
                SettingsPasswordVisibleBox.Text = plainPass;
                SettingsDefaultSourceBox.Text = _state.DefaultSource ?? string.Empty;
                SelectComboByTag(SettingsDefaultBlacklistCombo, _state.DefaultBlacklistMode);

                SingleSourceBox.Text = _state.SingleSource ?? string.Empty;
                SingleDestinationBox.Text = _state.SingleDestination ?? string.Empty;
                SingleMessageBox.Text = _state.SingleMessage ?? string.Empty;
                SelectComboByTag(SingleBlacklistCombo, _state.SingleBlacklistMode);
                UpdateCharCounter(SingleMessageBox.Text, SingleCharCounterText);

                GroupSourceBox.Text = _state.GroupSource ?? string.Empty;
                GroupDestinationsBox.Text = _state.GroupDestinations ?? string.Empty;
                GroupMessageBox.Text = _state.GroupMessage ?? string.Empty;
                SelectComboByTag(GroupBlacklistCombo, _state.GroupBlacklistMode);
                UpdateDestCount(GroupDestinationsBox.Text, GroupDestCountText);
                UpdateCharCounter(GroupMessageBox.Text, GroupCharCounterText);

                _p2pRows.Clear();
                if (_state.P2pRows != null)
                {
                    for (int i = 0; i < _state.P2pRows.Count; i++)
                    {
                        _p2pRows.Add(_state.P2pRows[i]);
                    }
                }

                SchedSingleSourceBox.Text = _state.SchedSingleSource ?? string.Empty;
                SchedSingleDestBox.Text = _state.SchedSingleDestination ?? string.Empty;
                SchedSingleMessageBox.Text = _state.SchedSingleMessage ?? string.Empty;
                SelectComboByTag(SchedSingleBlacklistCombo, _state.SchedSingleBlacklistMode);
                UpdateCharCounter(SchedSingleMessageBox.Text, SchedSingleCharCounterText);
                DateTime schedSingleDt = ParseIsoOrDefault(_state.SchedSingleDateTimeIso, DateTime.Now.AddMinutes(10));
                SetPersianDateBoxes(schedSingleDt, SchedSingleYearBox, SchedSingleMonthBox, SchedSingleDayBox, SchedSingleHourBox, SchedSingleMinuteBox, SchedSinglePreviewText);

                SchedGroupSourceBox.Text = _state.SchedGroupSource ?? string.Empty;
                SchedGroupDestBox.Text = _state.SchedGroupDestinations ?? string.Empty;
                SchedGroupMessageBox.Text = _state.SchedGroupMessage ?? string.Empty;
                SelectComboByTag(SchedGroupBlacklistCombo, _state.SchedGroupBlacklistMode);
                UpdateDestCount(SchedGroupDestBox.Text, SchedGroupDestCountText);
                UpdateCharCounter(SchedGroupMessageBox.Text, SchedGroupCharCounterText);
                DateTime schedGroupDt = ParseIsoOrDefault(_state.SchedGroupDateTimeIso, DateTime.Now.AddMinutes(15));
                SetPersianDateBoxes(schedGroupDt, SchedGroupYearBox, SchedGroupMonthBox, SchedGroupDayBox, SchedGroupHourBox, SchedGroupMinuteBox, SchedGroupPreviewText);

                _allTemplates.Clear();
                if (_state.CachedTemplates != null)
                {
                    for (int i = 0; i < _state.CachedTemplates.Count; i++)
                    {
                        _allTemplates.Add(_state.CachedTemplates[i]);
                    }
                }
                RefreshTemplateFilter();

                TemplateIdBox.Text = _state.TemplateIdInput ?? string.Empty;
                TemplateDestinationBox.Text = _state.TemplateDestination ?? string.Empty;
                SelectComboByTag(TemplateBlacklistCombo, _state.TemplateBlacklistMode);
                RebuildTemplateParamInputs(_state.TemplateParameters, null);
                SyncTemplateComboFromId();

                StatusMsgIdsBox.Text = _state.StatusMsgIdsInput ?? string.Empty;

                RefreshScheduledCollection();
                RefreshLogsCollection();
                UpdateCreditDisplays();
                UpdateSidebarSummary();
            }
            finally
            {
                _isLoadingUi = false;
            }
        }

        private void CaptureUiIntoState()
        {
            if (_state == null) return;

            _state.BaseUrl = (SettingsBaseUrlBox.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(_state.BaseUrl)) _state.BaseUrl = "https://sms.asanak.ir/webservice";
            _state.EncryptedPassword = StorageService.EncryptPassword(GetCurrentPassword());
            _state.DefaultSource = PersianUtils.NormalizeDigits(SettingsDefaultSourceBox.Text ?? string.Empty).Trim();
            _state.DefaultBlacklistMode = GetSelectedComboTagInt(SettingsDefaultBlacklistCombo, -1);

            _state.SingleSource = PersianUtils.NormalizeDigits(SingleSourceBox.Text ?? string.Empty).Trim();
            _state.SingleDestination = PersianUtils.NormalizeDigits(SingleDestinationBox.Text ?? string.Empty).Trim();
            _state.SingleMessage = SingleMessageBox.Text ?? string.Empty;
            _state.SingleBlacklistMode = GetSelectedComboTagInt(SingleBlacklistCombo, -1);

            _state.GroupSource = PersianUtils.NormalizeDigits(GroupSourceBox.Text ?? string.Empty).Trim();
            _state.GroupDestinations = GroupDestinationsBox.Text ?? string.Empty;
            _state.GroupMessage = GroupMessageBox.Text ?? string.Empty;
            _state.GroupBlacklistMode = GetSelectedComboTagInt(GroupBlacklistCombo, -1);

            _state.P2pRows = new List<P2pMessageRow>();
            for (int i = 0; i < _p2pRows.Count; i++)
            {
                _state.P2pRows.Add(_p2pRows[i]);
            }

            _state.SchedSingleSource = PersianUtils.NormalizeDigits(SchedSingleSourceBox.Text ?? string.Empty).Trim();
            _state.SchedSingleDestination = PersianUtils.NormalizeDigits(SchedSingleDestBox.Text ?? string.Empty).Trim();
            _state.SchedSingleMessage = SchedSingleMessageBox.Text ?? string.Empty;
            _state.SchedSingleBlacklistMode = GetSelectedComboTagInt(SchedSingleBlacklistCombo, -1);
            DateTime dt1;
            if (TryReadPersianDateBoxes(SchedSingleYearBox, SchedSingleMonthBox, SchedSingleDayBox, SchedSingleHourBox, SchedSingleMinuteBox, out dt1))
            {
                _state.SchedSingleDateTimeIso = dt1.ToString("O");
            }

            _state.SchedGroupSource = PersianUtils.NormalizeDigits(SchedGroupSourceBox.Text ?? string.Empty).Trim();
            _state.SchedGroupDestinations = SchedGroupDestBox.Text ?? string.Empty;
            _state.SchedGroupMessage = SchedGroupMessageBox.Text ?? string.Empty;
            _state.SchedGroupBlacklistMode = GetSelectedComboTagInt(SchedGroupBlacklistCombo, -1);
            DateTime dt2;
            if (TryReadPersianDateBoxes(SchedGroupYearBox, SchedGroupMonthBox, SchedGroupDayBox, SchedGroupHourBox, SchedGroupMinuteBox, out dt2))
            {
                _state.SchedGroupDateTimeIso = dt2.ToString("O");
            }

            _state.TemplateIdInput = PersianUtils.NormalizeDigits(TemplateIdBox.Text ?? string.Empty).Trim();
            _state.TemplateDestination = TemplateDestinationBox.Text ?? string.Empty;
            _state.TemplateBlacklistMode = GetSelectedComboTagInt(TemplateBlacklistCombo, -1);
            _state.TemplateParameters = ReadTemplateParamValues();

            _state.StatusMsgIdsInput = StatusMsgIdsBox.Text ?? string.Empty;

            UpdateSidebarSummary();
        }

        private void ScheduleAutoSave()
        {
            if (_isLoadingUi || _saveDebounceTimer == null) return;
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }

        private void SaveDebounceTimer_Tick(object sender, EventArgs e)
        {
            _saveDebounceTimer.Stop();
            SaveStateNow();
        }

        private void SaveStateNow()
        {
            CaptureUiIntoState();
            _storageService.SaveState(_state);
        }

        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _saveDebounceTimer.Stop();
            _schedulerService.Stop();
            SaveStateNow();
        }

        private void AnyInput_Changed(object sender, TextChangedEventArgs e)
        {
            ScheduleAutoSave();
        }

        private void AnySelection_Changed(object sender, SelectionChangedEventArgs e)
        {
            ScheduleAutoSave();
        }

        private void SettingsPasswordBox_PasswordChanged(object sender, RoutedEventArgs e)
        {
            if (_isLoadingUi || _isPasswordVisible) return;
            ScheduleAutoSave();
        }

        private void SettingsPasswordVisibleBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoadingUi || !_isPasswordVisible) return;
            SettingsPasswordBox.Password = SettingsPasswordVisibleBox.Text ?? string.Empty;
            ScheduleAutoSave();
        }

        private void TogglePasswordBtn_Click(object sender, RoutedEventArgs e)
        {
            _isPasswordVisible = !_isPasswordVisible;
            if (_isPasswordVisible)
            {
                SettingsPasswordVisibleBox.Text = SettingsPasswordBox.Password;
                SettingsPasswordBox.Visibility = Visibility.Collapsed;
                SettingsPasswordVisibleBox.Visibility = Visibility.Visible;
                TogglePasswordBtn.Content = "مخفی";
            }
            else
            {
                SettingsPasswordBox.Password = SettingsPasswordVisibleBox.Text;
                SettingsPasswordVisibleBox.Visibility = Visibility.Collapsed;
                SettingsPasswordBox.Visibility = Visibility.Visible;
                TogglePasswordBtn.Content = "نمایش";
            }
        }

        // ==================== NAVIGATION ====================

        private void Nav_Checked(object sender, RoutedEventArgs e)
        {
            RadioButton rb = sender as RadioButton;
            if (rb == null || rb.Tag == null) return;
            string target = rb.Tag.ToString();

            if (PanelDashboard == null || PageTitleText == null || _state == null) return;

            PanelDashboard.Visibility = target == "Dashboard" ? Visibility.Visible : Visibility.Collapsed;
            PanelSingleSms.Visibility = target == "SingleSms" ? Visibility.Visible : Visibility.Collapsed;
            PanelGroupSms.Visibility = target == "GroupSms" ? Visibility.Visible : Visibility.Collapsed;
            PanelP2pSms.Visibility = target == "P2pSms" ? Visibility.Visible : Visibility.Collapsed;
            PanelSchedSingle.Visibility = target == "SchedSingle" ? Visibility.Visible : Visibility.Collapsed;
            PanelSchedGroup.Visibility = target == "SchedGroup" ? Visibility.Visible : Visibility.Collapsed;
            PanelTemplateSms.Visibility = target == "TemplateSms" ? Visibility.Visible : Visibility.Collapsed;
            PanelMsgStatus.Visibility = target == "MsgStatus" ? Visibility.Visible : Visibility.Collapsed;
            PanelCredits.Visibility = target == "Credits" ? Visibility.Visible : Visibility.Collapsed;
            PanelTemplateList.Visibility = target == "TemplateList" ? Visibility.Visible : Visibility.Collapsed;
            PanelLogs.Visibility = target == "Logs" ? Visibility.Visible : Visibility.Collapsed;

            UpdateHeaderForSection(target);
        }

        private void UpdateHeaderForSection(string target)
        {
            if (target == "Dashboard")
            {
                PageTitleText.Text = "داشبورد و تنظیمات وب‌سروس";
                PageSubtitleText.Text = "مدیریت نام کاربری، رمز عبور، ذخیره خودکار در حافظه و وضعیت اعتبار";
                EndpointText.Text = string.IsNullOrWhiteSpace(_state.BaseUrl) ? "https://sms.asanak.ir/webservice" : _state.BaseUrl;
            }
            else if (target == "SingleSms")
            {
                PageTitleText.Text = "ارسال پیامک تکی";
                PageSubtitleText.Text = "ارسال یک پیامک به یک شماره مقصد";
                EndpointText.Text = "POST /v2rest/sendsms";
            }
            else if (target == "GroupSms")
            {
                PageTitleText.Text = "ارسال پیامک گروهی";
                PageSubtitleText.Text = "ارسال یک پیامک به لیست شماره‌ها (با پشتیبانی از ورود فایل اکسل)";
                EndpointText.Text = "POST /v2rest/sendsms";
            }
            else if (target == "P2pSms")
            {
                PageTitleText.Text = "ارسال پیامک نظیر به نظیر";
                PageSubtitleText.Text = "ارسال متن اختصاصی به هر گیرنده (با ورود مستقیم از اکسل)";
                EndpointText.Text = "POST /v2rest/p2psendsms";
            }
            else if (target == "SchedSingle")
            {
                PageTitleText.Text = "ارسال پیامک زماندار تکی";
                PageSubtitleText.Text = "ثبت پیامک تکی در صف زمان‌بندی شمسی و ارسال خودکار سر موعد";
                EndpointText.Text = "Scheduler -> POST /v2rest/sendsms";
            }
            else if (target == "SchedGroup")
            {
                PageTitleText.Text = "ارسال پیامک زماندار گروهی";
                PageSubtitleText.Text = "ورود لیست مخاطبین از اکسل و ارسال خودکار گروهی در زمان دلخواه";
                EndpointText.Text = "Scheduler -> POST /v2rest/sendsms";
            }
            else if (target == "TemplateSms")
            {
                PageTitleText.Text = "ارسال پیامک با قالب (خدماتی)";
                PageSubtitleText.Text = "ارسال سریع با الگوهای از پیش تعریف‌شده (تکی یا دسته‌ای از اکسل)";
                EndpointText.Text = "POST /v2rest/template";
            }
            else if (target == "MsgStatus")
            {
                PageTitleText.Text = "استعلام وضعیت پیامک";
                PageSubtitleText.Text = "بررسی وضعیت تحویل و زمان دریافت پیامک‌ها (تکی یا از اکسل)";
                EndpointText.Text = "POST /v2rest/msgstatus";
            }
            else if (target == "Credits")
            {
                PageTitleText.Text = "اعتبار پیامک و ریالی";
                PageSubtitleText.Text = "دریافت مانده اعتبار برحسب تعداد پیامک و مبلغ ریالی";
                EndpointText.Text = "POST /v2rest/getcredit & /getrialcredit";
            }
            else if (target == "TemplateList")
            {
                PageTitleText.Text = "لیست قالب‌های پیامکی";
                PageSubtitleText.Text = "مشاهده و جستجوی قالب‌های ثبت‌شده در پنل آسانک";
                EndpointText.Text = "POST /v2rest/templatelist";
            }
            else if (target == "Logs")
            {
                PageTitleText.Text = "گزارش و لاگ وب‌سروس";
                PageSubtitleText.Text = "مشاهده تاریخچه درخواست‌ها و پاسخ خام JSON دریافتی از سرور";
                EndpointText.Text = "API Inspector";
            }
        }

        private void QuickNav_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null || btn.Tag == null) return;
            string navName = btn.Tag.ToString();
            RadioButton target = FindName(navName) as RadioButton;
            if (target != null)
            {
                target.IsChecked = true;
            }
        }

        // ==================== CREDENTIALS & HELPERS ====================

        private bool EnsureCredentials(out string baseUrl, out string username, out string password)
        {
            SaveStateNow();
            baseUrl = _state.BaseUrl;
            username = _state.Username;
            password = GetCurrentPassword();

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                SetStatus("لطفاً ابتدا نام کاربری و رمز عبور وب‌سروس را در بخش «داشبورد و تنظیمات» وارد کنید.", false, null);
                NavDashboard.IsChecked = true;
                return false;
            }
            return true;
        }

        private string ResolveSource(string localSource)
        {
            string s = PersianUtils.NormalizeDigits(localSource ?? string.Empty).Trim();
            if (!string.IsNullOrEmpty(s)) return s;
            return PersianUtils.NormalizeDigits(SettingsDefaultSourceBox.Text ?? string.Empty).Trim();
        }

        private int? ResolveBlacklist(ComboBox localCombo)
        {
            int localVal = GetSelectedComboTagInt(localCombo, -1);
            if (localVal == 0 || localVal == 1) return localVal;

            int defVal = GetSelectedComboTagInt(SettingsDefaultBlacklistCombo, -1);
            if (defVal == 0 || defVal == 1) return defVal;

            return null;
        }

        // ==================== 1. SETTINGS & CREDITS ====================

        private async void TestConnectionAndSave_Click(object sender, RoutedEventArgs e)
        {
            string username = (SettingsUsernameBox.Text ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(username) &&
                !string.Equals(username, _state.Username ?? string.Empty, StringComparison.Ordinal))
            {
                string baseUrl = (SettingsBaseUrlBox.Text ?? string.Empty).Trim();
                if (string.IsNullOrWhiteSpace(baseUrl)) baseUrl = "https://sms.asanak.ir/webservice";

                // A newly saved account starts with a clean state so scheduled
                // jobs, cached credits, templates, logs, and form data cannot
                // leak into the new account.
                _state = new AppState
                {
                    BaseUrl = baseUrl,
                    Username = username,
                    EncryptedPassword = StorageService.EncryptPassword(GetCurrentPassword())
                };
                LoadStateIntoUi();
                SaveStateNow();
            }
            await RefreshBothCreditsAsync(true);
        }

        private async void RefreshCredits_Click(object sender, RoutedEventArgs e)
        {
            await RefreshBothCreditsAsync(false);
        }

        private async void FetchSmsCreditOnly_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            SetBusy(true, "در حال دریافت اعتبار پیامکی...");
            AsanakApiResult<decimal> res = await _apiClient.GetCreditAsync(baseUrl, user, pass);
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                _state.LastSmsCredit = PersianUtils.FormatNumber(res.Data) + " پیامک";
                _state.LastCreditUpdatedAt = PersianUtils.FormatPersianDateTimeWithSeconds(DateTime.Now);
                UpdateCreditDisplays();
                _storageService.SaveState(_state);
                AddLog("دریافت اعتبار پیامکی", true, "اعتبار پیامکی: " + _state.LastSmsCredit, res.RawJson);
                SetStatus("اعتبار پیامکی با موفقیت دریافت شد: " + _state.LastSmsCredit, true, _state.LastSmsCredit);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("دریافت اعتبار پیامکی", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        private async void FetchRialCreditOnly_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            SetBusy(true, "در حال دریافت اعتبار ریالی...");
            AsanakApiResult<decimal> res = await _apiClient.GetRialCreditAsync(baseUrl, user, pass);
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                _state.LastRialCredit = PersianUtils.FormatNumber(res.Data) + " ریال";
                _state.LastCreditUpdatedAt = PersianUtils.FormatPersianDateTimeWithSeconds(DateTime.Now);
                UpdateCreditDisplays();
                _storageService.SaveState(_state);
                AddLog("دریافت اعتبار ریالی", true, "اعتبار ریالی: " + _state.LastRialCredit, res.RawJson);
                SetStatus("اعتبار ریالی با موفقیت دریافت شد: " + _state.LastRialCredit, true, _state.LastRialCredit);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("دریافت اعتبار ریالی", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        private async Task RefreshBothCreditsAsync(bool showSavedMessage)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            SetBusy(true, "در حال برقراری ارتباط با وب‌سروس آسانک و دریافت اعتبار...");
            Task<AsanakApiResult<decimal>> smsTask = _apiClient.GetCreditAsync(baseUrl, user, pass);
            Task<AsanakApiResult<decimal>> rialTask = _apiClient.GetRialCreditAsync(baseUrl, user, pass);
            await Task.WhenAll(smsTask, rialTask);
            SetBusy(false, null);

            AsanakApiResult<decimal> smsRes = smsTask.Result;
            AsanakApiResult<decimal> rialRes = rialTask.Result;

            if (smsRes.IsSuccess)
            {
                _state.LastSmsCredit = PersianUtils.FormatNumber(smsRes.Data) + " پیامک";
            }
            if (rialRes.IsSuccess)
            {
                _state.LastRialCredit = PersianUtils.FormatNumber(rialRes.Data) + " ریال";
            }

            if (smsRes.IsSuccess || rialRes.IsSuccess)
            {
                _state.LastCreditUpdatedAt = PersianUtils.FormatPersianDateTimeWithSeconds(DateTime.Now);
                UpdateCreditDisplays();
                _storageService.SaveState(_state);
                string summary = string.Format("اتصال برقرار است — اعتبار پیامکی: {0} | اعتبار ریالی: {1}",
                    _state.LastSmsCredit, _state.LastRialCredit);
                AddLog("تست اتصال و اعتبار", true, summary, smsRes.RawJson);
                SetStatus(showSavedMessage ? "اطلاعات در حافظه ذخیره شد و " + summary : summary, true, null);
            }
            else
            {
                string err = smsRes.GetFriendlyMessage();
                AddLog("تست اتصال و اعتبار", false, err, smsRes.RawJson);
                SetStatus("اطلاعات ذخیره شد اما اتصال با خطا مواجه شد: " + err, false, smsRes.RawJson);
            }
        }

        private void OpenStorageFolder_Click(object sender, RoutedEventArgs e)
        {
            SaveStateNow();
            string dir = Path.GetDirectoryName(_storageService.StateFilePath);
            if (!string.IsNullOrEmpty(dir) && Directory.Exists(dir))
            {
                Process.Start("explorer.exe", dir);
            }
        }

        private void WebsiteLink_RequestNavigate(object sender, RequestNavigateEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true });
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                MessageBox.Show(this, "باز کردن سایت با خطا مواجه شد: " + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            catch (InvalidOperationException ex)
            {
                MessageBox.Show(this, "باز کردن سایت با خطا مواجه شد: " + ex.Message, "خطا", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            e.Handled = true;
        }

        // ==================== 2. SINGLE SMS ====================

        private void SingleMessageBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCharCounter(SingleMessageBox.Text, SingleCharCounterText);
            ScheduleAutoSave();
        }

        private void ClearSingleSms_Click(object sender, RoutedEventArgs e)
        {
            SingleDestinationBox.Text = string.Empty;
            SingleMessageBox.Text = string.Empty;
            SaveStateNow();
        }

        private async void SendSingleSms_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            string source = ResolveSource(SingleSourceBox.Text);
            string dest = PersianUtils.CleanPhoneNumber(SingleDestinationBox.Text);
            string msg = SingleMessageBox.Text ?? string.Empty;

            if (string.IsNullOrEmpty(source))
            {
                SetStatus("لطفاً شماره فرستنده (source) را وارد کنید.", false, null);
                return;
            }
            if (string.IsNullOrEmpty(dest))
            {
                SetStatus("لطفاً شماره گیرنده معتبر وارد کنید.", false, null);
                return;
            }
            if (string.IsNullOrWhiteSpace(msg))
            {
                SetStatus("متن پیامک نمی‌تواند خالی باشد.", false, null);
                return;
            }

            SetBusy(true, "در حال ارسال پیامک تکی...");
            AsanakApiResult<List<long>> res = await _apiClient.SendSmsAsync(
                baseUrl, user, pass, source, dest, msg, ResolveBlacklist(SingleBlacklistCombo));
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                string ids = res.Data != null && res.Data.Count > 0 ? string.Join(", ", res.Data) : "-";
                AddLog("ارسال پیامک تکی", true, string.Format("به {0} ارسال شد. شناسه: {1}", dest, ids), res.RawJson);
                SetStatus("پیامک تکی با موفقیت ارسال شد. شناسه پیامک: " + ids, true, ids);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("ارسال پیامک تکی", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        // ==================== 3. GROUP SMS ====================

        private void GroupDestinationsBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateDestCount(GroupDestinationsBox.Text, GroupDestCountText);
            ScheduleAutoSave();
        }

        private void GroupMessageBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCharCounter(GroupMessageBox.Text, GroupCharCounterText);
            ScheduleAutoSave();
        }

        private void DeduplicateGroup_Click(object sender, RoutedEventArgs e)
        {
            List<string> list = PersianUtils.ParsePhoneNumbers(GroupDestinationsBox.Text, true);
            GroupDestinationsBox.Text = string.Join(", ", list);
            SetStatus(string.Format("لیست پاکسازی شد: {0} شماره یکتا باقی ماند.", list.Count), true, null);
        }

        private void ClearGroupSms_Click(object sender, RoutedEventArgs e)
        {
            GroupDestinationsBox.Text = string.Empty;
            GroupMessageBox.Text = string.Empty;
            SaveStateNow();
        }

        private void ImportExcelGroup_Click(object sender, RoutedEventArgs e)
        {
            ImportColumnIntoTextBox(GroupDestinationsBox, "ستونی که شماره‌های موبایل گیرندگان در آن است را انتخاب کنید:", true);
        }

        private void ExportSampleGroupExcel_Click(object sender, RoutedEventArgs e)
        {
            List<List<string>> rows = new List<List<string>>();
            rows.Add(new List<string> { "Destination", "Name" });
            rows.Add(new List<string> { "09120000001", "کاربر نمونه اول" });
            rows.Add(new List<string> { "09120000002", "کاربر نمونه دوم" });
            SaveSampleExcel("نمونه_ارسال_گروهی.xlsx", rows);
        }

        private async void SendGroupSms_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            string source = ResolveSource(GroupSourceBox.Text);
            List<string> dests = PersianUtils.ParsePhoneNumbers(GroupDestinationsBox.Text, true);
            string msg = GroupMessageBox.Text ?? string.Empty;

            if (string.IsNullOrEmpty(source))
            {
                SetStatus("لطفاً شماره فرستنده (source) را وارد کنید.", false, null);
                return;
            }
            if (dests.Count == 0)
            {
                SetStatus("حداقل یک شماره مقصد وارد کنید یا از اکسل بارگذاری نمایید.", false, null);
                return;
            }
            if (string.IsNullOrWhiteSpace(msg))
            {
                SetStatus("متن پیامک گروهی نمی‌تواند خالی باشد.", false, null);
                return;
            }

            string joinedDest = string.Join(",", dests);
            SetBusy(true, string.Format("در حال ارسال پیامک گروهی به {0} شماره...", dests.Count));
            AsanakApiResult<List<long>> res = await _apiClient.SendSmsAsync(
                baseUrl, user, pass, source, joinedDest, msg, ResolveBlacklist(GroupBlacklistCombo));
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                string ids = res.Data != null && res.Data.Count > 0 ? string.Join(", ", res.Data) : "-";
                AddLog("ارسال پیامک گروهی", true, string.Format("ارسال به {0} شماره. شناسه‌ها: {1}", dests.Count, ids), res.RawJson);
                SetStatus(string.Format("پیامک گروهی به {0} شماره با موفقیت ارسال شد. شناسه‌ها: {1}", dests.Count, ids), true, ids);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("ارسال پیامک گروهی", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        // ==================== 4. P2P SMS ====================

        private void AddP2pRow_Click(object sender, RoutedEventArgs e)
        {
            _p2pRows.Add(new P2pMessageRow
            {
                Source = ResolveSource(string.Empty),
                Destination = string.Empty,
                Message = string.Empty,
                SendToBlacklist = string.Empty
            });
            ScheduleAutoSave();
        }

        private void FillP2pDefaultSource_Click(object sender, RoutedEventArgs e)
        {
            string defSource = ResolveSource(string.Empty);
            if (string.IsNullOrEmpty(defSource))
            {
                SetStatus("ابتدا شماره فرستنده پیش‌فرض را در بخش تنظیمات وارد کنید.", false, null);
                return;
            }
            for (int i = 0; i < _p2pRows.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(_p2pRows[i].Source))
                {
                    _p2pRows[i].Source = defSource;
                }
            }
            P2pGrid.Items.Refresh();
            ScheduleAutoSave();
        }

        private void DeleteSelectedP2pRow_Click(object sender, RoutedEventArgs e)
        {
            P2pMessageRow row = P2pGrid.SelectedItem as P2pMessageRow;
            if (row != null)
            {
                _p2pRows.Remove(row);
                ScheduleAutoSave();
            }
        }

        private void ClearP2pRows_Click(object sender, RoutedEventArgs e)
        {
            _p2pRows.Clear();
            P2pResultCard.Visibility = Visibility.Collapsed;
            SaveStateNow();
        }

        private void P2pGrid_CellEditEnding(object sender, DataGridCellEditEndingEventArgs e)
        {
            ScheduleAutoSave();
        }

        private void ImportExcelP2p_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = CreateExcelOpenDialog("انتخاب فایل اکسل برای ارسال نظیر به نظیر");
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                ExcelTableData table = ExcelImportExportService.ReadTable(dlg.FileName);
                if (table.Rows.Count == 0)
                {
                    SetStatus("فایل انتخاب‌شده خالی است.", false, null);
                    return;
                }

                string defSource = ResolveSource(string.Empty);
                int added = 0;
                for (int r = 0; r < table.Rows.Count; r++)
                {
                    List<string> cols = table.Rows[r];
                    string src = defSource;
                    string dst = string.Empty;
                    string msg = string.Empty;
                    string blk = string.Empty;

                    if (cols.Count == 2)
                    {
                        dst = PersianUtils.CleanPhoneNumber(cols[0]);
                        msg = (cols[1] ?? string.Empty).Trim();
                    }
                    else if (cols.Count >= 3)
                    {
                        string c0 = PersianUtils.CleanPhoneNumber(cols[0]);
                        src = string.IsNullOrEmpty(c0) ? defSource : c0;
                        dst = PersianUtils.CleanPhoneNumber(cols[1]);
                        msg = (cols[2] ?? string.Empty).Trim();
                        if (cols.Count >= 4)
                        {
                            string b = PersianUtils.NormalizeDigits(cols[3] ?? string.Empty).Trim();
                            if (b == "0" || b == "1") blk = b;
                        }
                    }

                    if (!string.IsNullOrEmpty(dst) && !string.IsNullOrEmpty(msg))
                    {
                        _p2pRows.Add(new P2pMessageRow
                        {
                            Source = src,
                            Destination = dst,
                            Message = msg,
                            SendToBlacklist = blk
                        });
                        added++;
                    }
                }

                SaveStateNow();
                SetStatus(string.Format("{0} ردیف از اکسل به جدول نظیر به نظیر اضافه شد.", added), true, null);
            }
            catch (Exception ex)
            {
                SetStatus("خطا در خواندن فایل اکسل: " + ex.Message, false, null);
            }
        }

        private void ExportSampleP2pExcel_Click(object sender, RoutedEventArgs e)
        {
            string defSource = ResolveSource(string.Empty);
            if (string.IsNullOrEmpty(defSource)) defSource = "98210000000";

            List<List<string>> rows = new List<List<string>>();
            rows.Add(new List<string> { "Source", "Destination", "Message", "SendToBlacklist" });
            rows.Add(new List<string> { defSource, "09120000001", "سلام علی جان، سفارش شما ثبت شد.", "1" });
            rows.Add(new List<string> { defSource, "09120000002", "سلام سارا خانم، کد رهگیری شما: 4521", "0" });
            SaveSampleExcel("نمونه_نظیر_به_نظیر.xlsx", rows);
        }

        private async void SendP2pSms_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            P2pGrid.CommitEdit(DataGridEditingUnit.Row, true);
            List<P2pMessageRow> validRows = new List<P2pMessageRow>();
            string defSource = ResolveSource(string.Empty);

            for (int i = 0; i < _p2pRows.Count; i++)
            {
                P2pMessageRow r = _p2pRows[i];
                string dst = PersianUtils.CleanPhoneNumber(r.Destination);
                string msg = (r.Message ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(dst) && string.IsNullOrEmpty(msg)) continue;

                string src = PersianUtils.CleanPhoneNumber(r.Source);
                if (string.IsNullOrEmpty(src)) src = defSource;

                if (string.IsNullOrEmpty(src) || string.IsNullOrEmpty(dst) || string.IsNullOrEmpty(msg))
                {
                    SetStatus(string.Format("ردیف {0} ناقص است (فرستنده، گیرنده و متن الزامی است).", i + 1), false, null);
                    return;
                }

                validRows.Add(new P2pMessageRow
                {
                    Source = src,
                    Destination = dst,
                    Message = msg,
                    SendToBlacklist = (r.SendToBlacklist ?? string.Empty).Trim()
                });
            }

            if (validRows.Count == 0)
            {
                SetStatus("جدول نظیر به نظیر خالی است. ردیف اضافه کنید یا از اکسل وارد نمایید.", false, null);
                return;
            }

            SetBusy(true, string.Format("در حال ارسال {0} پیامک نظیر به نظیر...", validRows.Count));
            AsanakApiResult<List<P2pSendResultItem>> res = await _apiClient.SendP2pSmsAsync(baseUrl, user, pass, validRows);
            SetBusy(false, null);

            if (res.Data != null && res.Data.Count > 0)
            {
                P2pResultGrid.ItemsSource = res.Data;
                P2pResultCard.Visibility = Visibility.Visible;
            }

            if (res.IsSuccess)
            {
                AddLog("ارسال نظیر به نظیر", true, string.Format("{0} ردیف با موفقیت به سرور ارسال شد.", validRows.Count), res.RawJson);
                SetStatus(string.Format("ارسال نظیر به نظیر ({0} ردیف) با موفقیت انجام شد.", validRows.Count), true, res.RawJson);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("ارسال نظیر به نظیر", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        // ==================== 5. SCHEDULED SINGLE SMS ====================

        private void SchedSingleMessageBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCharCounter(SchedSingleMessageBox.Text, SchedSingleCharCounterText);
            ScheduleAutoSave();
        }

        private void SchedSingleDateChanged(object sender, TextChangedEventArgs e)
        {
            UpdatePersianDatePreview(SchedSingleYearBox, SchedSingleMonthBox, SchedSingleDayBox, SchedSingleHourBox, SchedSingleMinuteBox, SchedSinglePreviewText);
            ScheduleAutoSave();
        }

        private void SchedSingleQuick_Click(object sender, RoutedEventArgs e)
        {
            ApplyQuickSchedulePreset(sender as Button, SchedSingleYearBox, SchedSingleMonthBox, SchedSingleDayBox, SchedSingleHourBox, SchedSingleMinuteBox, SchedSinglePreviewText);
        }

        private void AddSchedSingleJob_Click(object sender, RoutedEventArgs e)
        {
            string source = ResolveSource(SchedSingleSourceBox.Text);
            string dest = PersianUtils.CleanPhoneNumber(SchedSingleDestBox.Text);
            string msg = SchedSingleMessageBox.Text ?? string.Empty;

            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(dest) || string.IsNullOrWhiteSpace(msg))
            {
                SetStatus("لطفاً شماره فرستنده، شماره گیرنده و متن پیامک را وارد کنید.", false, null);
                return;
            }

            DateTime dt;
            if (!TryReadPersianDateBoxes(SchedSingleYearBox, SchedSingleMonthBox, SchedSingleDayBox, SchedSingleHourBox, SchedSingleMinuteBox, out dt))
            {
                SetStatus("تاریخ یا ساعت شمسی واردشده معتبر نیست.", false, null);
                return;
            }

            ScheduledSmsJob job = new ScheduledSmsJob
            {
                IsGroup = false,
                Title = "تکی به " + dest,
                Source = source,
                Destinations = dest,
                Message = msg,
                BlacklistMode = ResolveBlacklist(SchedSingleBlacklistCombo) ?? -1,
                ScheduledAtLocal = dt,
                CreatedAtLocal = DateTime.Now,
                Status = "Pending",
                ResultSummary = "در صف انتظار برای " + PersianUtils.FormatPersianDateTime(dt)
            };

            _state.ScheduledJobs.Insert(0, job);
            SaveStateNow();
            RefreshScheduledCollection();
            AddLog("زمان‌بندی تکی", true, string.Format("پیامک [{0}] برای {1} ثبت شد.", job.Id, job.ScheduledPersianTime), null);
            SetStatus("پیامک زماندار تکی در صف ثبت شد و در ساعت مقرر ارسال می‌شود.", true, job.Id);
        }

        // ==================== 6. SCHEDULED GROUP SMS ====================

        private void SchedGroupDestBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateDestCount(SchedGroupDestBox.Text, SchedGroupDestCountText);
            ScheduleAutoSave();
        }

        private void SchedGroupMessageBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateCharCounter(SchedGroupMessageBox.Text, SchedGroupCharCounterText);
            ScheduleAutoSave();
        }

        private void DeduplicateSchedGroup_Click(object sender, RoutedEventArgs e)
        {
            List<string> list = PersianUtils.ParsePhoneNumbers(SchedGroupDestBox.Text, true);
            SchedGroupDestBox.Text = string.Join(", ", list);
            SetStatus(string.Format("لیست پاکسازی شد: {0} شماره یکتا باقی ماند.", list.Count), true, null);
        }

        private void ImportExcelSchedGroup_Click(object sender, RoutedEventArgs e)
        {
            ImportColumnIntoTextBox(SchedGroupDestBox, "ستونی که شماره‌های گیرندگان در آن است را انتخاب کنید:", true);
        }

        private void SchedGroupDateChanged(object sender, TextChangedEventArgs e)
        {
            UpdatePersianDatePreview(SchedGroupYearBox, SchedGroupMonthBox, SchedGroupDayBox, SchedGroupHourBox, SchedGroupMinuteBox, SchedGroupPreviewText);
            ScheduleAutoSave();
        }

        private void SchedGroupQuick_Click(object sender, RoutedEventArgs e)
        {
            ApplyQuickSchedulePreset(sender as Button, SchedGroupYearBox, SchedGroupMonthBox, SchedGroupDayBox, SchedGroupHourBox, SchedGroupMinuteBox, SchedGroupPreviewText);
        }

        private void AddSchedGroupJob_Click(object sender, RoutedEventArgs e)
        {
            string source = ResolveSource(SchedGroupSourceBox.Text);
            List<string> dests = PersianUtils.ParsePhoneNumbers(SchedGroupDestBox.Text, true);
            string msg = SchedGroupMessageBox.Text ?? string.Empty;

            if (string.IsNullOrEmpty(source) || dests.Count == 0 || string.IsNullOrWhiteSpace(msg))
            {
                SetStatus("لطفاً فرستنده، حداقل یک شماره مقصد و متن پیامک را وارد کنید.", false, null);
                return;
            }

            DateTime dt;
            if (!TryReadPersianDateBoxes(SchedGroupYearBox, SchedGroupMonthBox, SchedGroupDayBox, SchedGroupHourBox, SchedGroupMinuteBox, out dt))
            {
                SetStatus("تاریخ یا ساعت شمسی واردشده معتبر نیست.", false, null);
                return;
            }

            ScheduledSmsJob job = new ScheduledSmsJob
            {
                IsGroup = true,
                Title = string.Format("گروهی ({0} شماره)", dests.Count),
                Source = source,
                Destinations = string.Join(",", dests),
                Message = msg,
                BlacklistMode = ResolveBlacklist(SchedGroupBlacklistCombo) ?? -1,
                ScheduledAtLocal = dt,
                CreatedAtLocal = DateTime.Now,
                Status = "Pending",
                ResultSummary = "در صف انتظار برای " + PersianUtils.FormatPersianDateTime(dt)
            };

            _state.ScheduledJobs.Insert(0, job);
            SaveStateNow();
            RefreshScheduledCollection();
            AddLog("زمان‌بندی گروهی", true, string.Format("ارسال گروهی [{0}] برای {1} شماره در {2} ثبت شد.", job.Id, dests.Count, job.ScheduledPersianTime), null);
            SetStatus(string.Format("پیامک زماندار گروهی ({0} شماره) در صف ثبت شد.", dests.Count), true, job.Id);
        }

        private void SchedulerService_JobsChanged(object sender, EventArgs e)
        {
            RefreshScheduledCollection();
            UpdateSidebarSummary();
        }

        private void RefreshScheduledCollection()
        {
            _scheduledJobs.Clear();
            if (_state != null && _state.ScheduledJobs != null)
            {
                for (int i = 0; i < _state.ScheduledJobs.Count; i++)
                {
                    _scheduledJobs.Add(_state.ScheduledJobs[i]);
                }
            }
            UpdateSidebarSummary();
        }

        private async void RunSelectedScheduledJob_Click(object sender, RoutedEventArgs e)
        {
            await RunSelectedJobFromGrid(SchedQueueGrid1);
        }

        private async void RunSelectedScheduledJob2_Click(object sender, RoutedEventArgs e)
        {
            await RunSelectedJobFromGrid(SchedQueueGrid2);
        }

        private async Task RunSelectedJobFromGrid(DataGrid grid)
        {
            ScheduledSmsJob job = grid.SelectedItem as ScheduledSmsJob;
            if (job == null)
            {
                SetStatus("ابتدا یک ردیف از جدول صف زماندار انتخاب کنید.", false, null);
                return;
            }
            await _schedulerService.ExecuteJobAsync(job);
        }

        private void CancelSelectedScheduledJob_Click(object sender, RoutedEventArgs e)
        {
            CancelJobFromGrid(SchedQueueGrid1);
        }

        private void CancelSelectedScheduledJob2_Click(object sender, RoutedEventArgs e)
        {
            CancelJobFromGrid(SchedQueueGrid2);
        }

        private void CancelJobFromGrid(DataGrid grid)
        {
            ScheduledSmsJob job = grid.SelectedItem as ScheduledSmsJob;
            if (job == null) return;
            if (job.Status == "Pending")
            {
                job.Status = "Cancelled";
                job.ResultSummary = "لغو شده توسط کاربر";
                SaveStateNow();
                RefreshScheduledCollection();
            }
        }

        private void DeleteSelectedScheduledJob_Click(object sender, RoutedEventArgs e)
        {
            DeleteJobFromGrid(SchedQueueGrid1);
        }

        private void DeleteSelectedScheduledJob2_Click(object sender, RoutedEventArgs e)
        {
            DeleteJobFromGrid(SchedQueueGrid2);
        }

        private void DeleteJobFromGrid(DataGrid grid)
        {
            ScheduledSmsJob job = grid.SelectedItem as ScheduledSmsJob;
            if (job == null) return;
            _state.ScheduledJobs.Remove(job);
            SaveStateNow();
            RefreshScheduledCollection();
        }

        // ==================== 7. TEMPLATE (SERVICE) SMS ====================

        private async void FetchTemplatesForSend_Click(object sender, RoutedEventArgs e)
        {
            await FetchTemplateListAsync();
        }

        private void TemplateSelectorCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            TemplateListItem selected = TemplateSelectorCombo.SelectedItem as TemplateListItem;
            if (selected == null) return;

            _isLoadingUi = true;
            try
            {
                TemplateIdBox.Text = selected.Id.ToString(CultureInfo.InvariantCulture);
                TemplatePreviewText.Text = selected.Template;
                List<string> placeholders = selected.ExtractPlaceholders();
                RebuildTemplateParamInputs(ReadTemplateParamValues(), placeholders);
            }
            finally
            {
                _isLoadingUi = false;
            }
            ScheduleAutoSave();
        }

        private void TemplateIdBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isLoadingUi) return;
            SyncTemplateComboFromId();
            ScheduleAutoSave();
        }

        private void SyncTemplateComboFromId()
        {
            int id;
            if (!int.TryParse(PersianUtils.NormalizeDigits(TemplateIdBox.Text ?? string.Empty).Trim(), out id))
            {
                return;
            }
            for (int i = 0; i < _allTemplates.Count; i++)
            {
                if (_allTemplates[i].Id == id)
                {
                    bool prev = _isLoadingUi;
                    _isLoadingUi = true;
                    TemplateSelectorCombo.SelectedItem = _allTemplates[i];
                    TemplatePreviewText.Text = _allTemplates[i].Template;
                    _isLoadingUi = prev;
                    return;
                }
            }
        }

        private void RebuildTemplateParamInputs(List<string> existingValues, List<string> placeholderLabels)
        {
            TemplateParamsPanel.Children.Clear();
            _templateParamBoxes.Clear();

            int count = existingValues != null ? existingValues.Count : 0;
            if (placeholderLabels != null && placeholderLabels.Count > 0)
            {
                count = placeholderLabels.Count;
            }
            if (count == 0)
            {
                count = 1;
            }

            for (int i = 0; i < count; i++)
            {
                string labelText = placeholderLabels != null && i < placeholderLabels.Count
                    ? string.Format("پارامتر {0} ({{{{{1}}}}}):", i + 1, placeholderLabels[i])
                    : string.Format("پارامتر شماره {0}:", i + 1);
                string value = existingValues != null && i < existingValues.Count ? existingValues[i] : string.Empty;
                string key = placeholderLabels != null && i < placeholderLabels.Count
                    ? placeholderLabels[i]
                    : string.Empty;
                AddParamRowControl(labelText, value, key);
            }
        }
        private void AddParamRowControl(string labelText, string initialValue, string paramKey = "")
        {
            Grid row = new Grid();
            row.Margin = new Thickness(0, 0, 0, 8);
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(170) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            TextBlock lbl = new TextBlock
            {
                Text = labelText,
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush")
            };
            Grid.SetColumn(lbl, 0);

            TextBox box = new TextBox
            {
                Style = (Style)FindResource("ModernTextBox"),
                Text = initialValue ?? string.Empty,
                Tag = paramKey ?? string.Empty
            };
            box.TextChanged += AnyInput_Changed;
            Grid.SetColumn(box, 1);

            row.Children.Add(lbl);
            row.Children.Add(box);
            TemplateParamsPanel.Children.Add(row);
            _templateParamBoxes.Add(box);
        }

        private void AddTemplateParam_Click(object sender, RoutedEventArgs e)
        {
            int nextIndex = _templateParamBoxes.Count + 1;
            AddParamRowControl(string.Format("پارامتر شماره {0}:", nextIndex), string.Empty);
            ScheduleAutoSave();
        }

        private void RemoveTemplateParam_Click(object sender, RoutedEventArgs e)
        {
            if (_templateParamBoxes.Count <= 0) return;
            int last = _templateParamBoxes.Count - 1;
            _templateParamBoxes.RemoveAt(last);
            TemplateParamsPanel.Children.RemoveAt(last);
            ScheduleAutoSave();
        }

        private List<string> ReadTemplateParamValues()
        {
            List<string> list = new List<string>();
            for (int i = 0; i < _templateParamBoxes.Count; i++)
            {
                list.Add(_templateParamBoxes[i].Text ?? string.Empty);
            }
            return list;
        }
        private Dictionary<string, string> ReadTemplateParamMap()
        {
            Dictionary<string, string> dict = new Dictionary<string, string>();
            for (int i = 0; i < _templateParamBoxes.Count; i++)
            {
                string key = Convert.ToString(_templateParamBoxes[i].Tag ?? string.Empty).Trim();
                if (string.IsNullOrEmpty(key))
                {
                    key = "param" + (i + 1);
                }
                dict[key] = _templateParamBoxes[i].Text ?? string.Empty;
            }
            return dict;
        }

        private void ImportExcelTemplateDests_Click(object sender, RoutedEventArgs e)
        {
            ImportColumnIntoTextBox(TemplateDestinationBox, "ستونی که شماره‌های مقصد در آن است را انتخاب کنید:", true);
        }

        private async void SendTemplateSms_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            int templateId;
            if (!int.TryParse(PersianUtils.NormalizeDigits(TemplateIdBox.Text ?? string.Empty).Trim(), out templateId) || templateId <= 0)
            {
                SetStatus("شناسه قالب (template_id) معتبر نیست.", false, null);
                return;
            }

            List<string> dests = PersianUtils.ParsePhoneNumbers(TemplateDestinationBox.Text, true);
            if (dests.Count == 0)
            {
                SetStatus("لطفاً حداقل یک شماره مقصد وارد کنید.", false, null);
                return;
            }
            Dictionary<string, string> parameters = ReadTemplateParamMap();
            SetBusy(true, "در حال ارسال پیامک خدماتی با قالب...");
            AsanakApiResult<List<long>> res = await _apiClient.SendTemplateSmsAsync(
                baseUrl, user, pass, templateId, string.Join(",", dests), parameters, ResolveBlacklist(TemplateBlacklistCombo));            
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                string ids = res.Data != null && res.Data.Count > 0 ? string.Join(", ", res.Data) : "-";
                AddLog("ارسال با قالب", true, string.Format("قالب #{0} به {1} شماره ارسال شد. شناسه: {2}", templateId, dests.Count, ids), res.RawJson);
                SetStatus("پیامک با قالب با موفقیت ارسال شد. شناسه: " + ids, true, ids);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("ارسال با قالب", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        private void ImportExcelTemplateBatch_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = CreateExcelOpenDialog("انتخاب فایل اکسل برای ارسال دسته‌ای با قالب");
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                ExcelTableData table = ExcelImportExportService.ReadTable(dlg.FileName);
                if (table.Rows.Count == 0)
                {
                    SetStatus("فایل اکسل خالی است.", false, null);
                    return;
                }

                _templateBatchRows.Clear();
                for (int r = 0; r < table.Rows.Count; r++)
                {
                    List<string> cols = table.Rows[r];
                    if (cols.Count == 0) continue;
                    string dest = PersianUtils.CleanPhoneNumber(cols[0]);
                    if (string.IsNullOrEmpty(dest)) continue;

                    List<string> p = new List<string>();
                    for (int c = 1; c < cols.Count; c++)
                    {
                        p.Add((cols[c] ?? string.Empty).Trim());
                    }

                    _templateBatchRows.Add(new TemplateBatchRow
                    {
                        RowNumber = _templateBatchRows.Count + 1,
                        Destination = dest,
                        Parameters = p,
                        Status = "آماده ارسال"
                    });
                }

                SetStatus(string.Format("{0} ردیف از اکسل برای ارسال با قالب بارگذاری شد.", _templateBatchRows.Count), true, null);
            }
            catch (Exception ex)
            {
                SetStatus("خطا در خواندن اکسل: " + ex.Message, false, null);
            }
        }

        private void ExportSampleTemplateExcel_Click(object sender, RoutedEventArgs e)
        {
            List<List<string>> rows = new List<List<string>>();
            rows.Add(new List<string> { "Destination", "Param1", "Param2" });
            rows.Add(new List<string> { "09120000001", "12345", "علی رضایی" });
            rows.Add(new List<string> { "09120000002", "67890", "مریم کریمی" });
            SaveSampleExcel("نمونه_ارسال_با_قالب.xlsx", rows);
        }

        private async void SendTemplateBatch_Click(object sender, RoutedEventArgs e)
        {
            if (_templateBatchRows.Count == 0)
            {
                SetStatus("ابتدا فایل اکسل ارسال دسته‌ای با قالب را وارد کنید.", false, null);
                return;
            }

            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            int templateId;
            if (!int.TryParse(PersianUtils.NormalizeDigits(TemplateIdBox.Text ?? string.Empty).Trim(), out templateId) || templateId <= 0)
            {
                SetStatus("لطفاً شناسه قالب (template_id) را وارد کنید.", false, null);
                return;
            }
           
            
           

            int? blacklist = ResolveBlacklist(TemplateBlacklistCombo);
            int successCount = 0;
            int failCount = 0;

            SendTemplateBatchBtn.IsEnabled = false;
            SetBusy(true, string.Format("در حال ارسال دسته‌ای با قالب ({0} ردیف)...", _templateBatchRows.Count));

            for (int i = 0; i < _templateBatchRows.Count; i++)
            {
                TemplateBatchRow row = _templateBatchRows[i];
                row.Status = "در حال ارسال...";
                TemplateBatchGrid.Items.Refresh();
            
                Dictionary<string, string> paramMap = new Dictionary<string, string>();
                for (int p = 0; p < row.Parameters.Count; p++)
                {
                    string key = (p < _templateParamBoxes.Count && !string.IsNullOrWhiteSpace(Convert.ToString(_templateParamBoxes[p].Tag)))
                        ? Convert.ToString(_templateParamBoxes[p].Tag).Trim()
                        : "param" + (p + 1);
                    paramMap[key] = row.Parameters[p] ?? string.Empty;
                }

                 AsanakApiResult<List<long>> res = await _apiClient.SendTemplateSmsAsync(
                    baseUrl, user, pass, templateId, row.Destination, paramMap, blacklist);

                if (res.IsSuccess)
                {
                    successCount++;
                    string ids = res.Data != null && res.Data.Count > 0 ? string.Join(",", res.Data) : "OK";
                    row.Status = "ارسال شد (" + ids + ")";
                }
                else
                {
                    failCount++;
                    row.Status = "خطا: " + res.GetFriendlyMessage();
                }
                TemplateBatchGrid.Items.Refresh();
            }

            SetBusy(false, null);
            SendTemplateBatchBtn.IsEnabled = true;

            string summary = string.Format("ارسال دسته‌ای با قالب پایان یافت — موفق: {0} | ناموفق: {1}", successCount, failCount);
            AddLog("ارسال دسته‌ای با قالب", failCount == 0, summary, null);
            SetStatus(summary, failCount == 0, null);
        }

        // ==================== 8. MESSAGE STATUS ====================

        private void ImportExcelMsgIds_Click(object sender, RoutedEventArgs e)
        {
            ImportColumnIntoTextBox(StatusMsgIdsBox, "ستونی که شناسه پیامک‌ها (MsgID) در آن است را انتخاب کنید:", false);
        }

        private void ExportSampleMsgIdExcel_Click(object sender, RoutedEventArgs e)
        {
            List<List<string>> rows = new List<List<string>>();
            rows.Add(new List<string> { "MsgID" });
            rows.Add(new List<string> { "1900001" });
            rows.Add(new List<string> { "1900002" });
            SaveSampleExcel("نمونه_استعلام_وضعیت.xlsx", rows);
        }

        private async void QueryMsgStatus_Click(object sender, RoutedEventArgs e)
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            List<string> msgIds = PersianUtils.ParseTokens(StatusMsgIdsBox.Text, true);
            if (msgIds.Count == 0)
            {
                SetStatus("لطفاً حداقل یک شناسه پیامک (msgid) وارد کنید.", false, null);
                return;
            }

            SetBusy(true, string.Format("در حال استعلام وضعیت {0} شناسه پیامک...", msgIds.Count));
            List<MsgStatusItem> allItems = new List<MsgStatusItem>();
            string lastError = null;
            string lastRaw = null;

            for (int i = 0; i < msgIds.Count; i++)
            {
                AsanakApiResult<List<MsgStatusItem>> res = await _apiClient.GetMsgStatusAsync(baseUrl, user, pass, msgIds[i]);
                lastRaw = res.RawJson;
                if (res.IsSuccess && res.Data != null)
                {
                    allItems.AddRange(res.Data);
                }
                else
                {
                    lastError = res.GetFriendlyMessage();
                    allItems.Add(new MsgStatusItem
                    {
                        MsgID = msgIds[i],
                        Status = "-",
                        SendTime = "-",
                        DeliverTime = lastError
                    });
                }
            }

            SetBusy(false, null);
            MsgStatusGrid.ItemsSource = allItems;

            if (lastError == null)
            {
                AddLog("استعلام وضعیت پیامک", true, string.Format("وضعیت {0} پیامک دریافت شد.", allItems.Count), lastRaw);
                SetStatus(string.Format("استعلام وضعیت با موفقیت انجام شد ({0} رکورد).", allItems.Count), true, null);
            }
            else
            {
                AddLog("استعلام وضعیت پیامک", false, lastError, lastRaw);
                SetStatus("نتایج استعلام دریافت شد (برخی موارد با خطا: " + lastError + ")", false, lastRaw);
            }
        }

        // ==================== 9 & 10. TEMPLATE LIST ====================

        private async void FetchTemplateList_Click(object sender, RoutedEventArgs e)
        {
            await FetchTemplateListAsync();
        }

        private async void FetchTemplatesFromSettings_Click(object sender, RoutedEventArgs e)
        {
            await FetchTemplateListAsync();
        }

        private async Task FetchTemplateListAsync()
        {
            string baseUrl, user, pass;
            if (!EnsureCredentials(out baseUrl, out user, out pass)) return;

            SetBusy(true, "در حال دریافت لیست قالب‌ها از وب‌سروس آسانک...");
            AsanakApiResult<List<TemplateListItem>> res = await _apiClient.GetTemplateListAsync(baseUrl, user, pass);
            SetBusy(false, null);

            if (res.IsSuccess)
            {
                _allTemplates.Clear();
                _state.CachedTemplates.Clear();
                if (res.Data != null)
                {
                    for (int i = 0; i < res.Data.Count; i++)
                    {
                        _allTemplates.Add(res.Data[i]);
                        _state.CachedTemplates.Add(res.Data[i]);
                    }
                }
                RefreshTemplateFilter();
                UpdateSidebarSummary();
                _storageService.SaveState(_state);

                AddLog("دریافت لیست قالب‌ها", true, string.Format("{0} قالب دریافت و در حافظه ذخیره شد.", _allTemplates.Count), res.RawJson);
                SetStatus(string.Format("{0} قالب با موفقیت دریافت شد.", _allTemplates.Count), true, null);
            }
            else
            {
                string err = res.GetFriendlyMessage();
                AddLog("دریافت لیست قالب‌ها", false, err, res.RawJson);
                SetStatus(err, false, res.RawJson);
            }
        }

        private void TemplateSearchBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            RefreshTemplateFilter();
        }

        private void RefreshTemplateFilter()
        {
            string query = (TemplateSearchBox != null ? TemplateSearchBox.Text : string.Empty) ?? string.Empty;
            query = query.Trim();

            _filteredTemplates.Clear();
            for (int i = 0; i < _allTemplates.Count; i++)
            {
                TemplateListItem item = _allTemplates[i];
                if (string.IsNullOrEmpty(query) ||
                    item.Id.ToString(CultureInfo.InvariantCulture).Contains(query) ||
                    (item.Template != null && item.Template.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0))
                {
                    _filteredTemplates.Add(item);
                }
            }
        }

        private void UseTemplateFromList_Click(object sender, RoutedEventArgs e)
        {
            Button btn = sender as Button;
            if (btn == null) return;
            TemplateListItem item = btn.Tag as TemplateListItem;
            if (item == null) return;

            NavTemplateSms.IsChecked = true;
            TemplateSelectorCombo.SelectedItem = item;
            TemplateIdBox.Text = item.Id.ToString(CultureInfo.InvariantCulture);
            TemplatePreviewText.Text = item.Template;
            RebuildTemplateParamInputs(null, item.ExtractPlaceholders());
            SaveStateNow();
        }

        // ==================== 11. LOGS ====================

        private void AddLog(string operation, bool isSuccess, string summary, string rawJson)
        {
            SmsLogEntry entry = new SmsLogEntry
            {
                Timestamp = PersianUtils.FormatPersianDateTimeWithSeconds(DateTime.Now),
                Operation = operation,
                IsSuccess = isSuccess,
                Summary = summary,
                RawResponse = rawJson ?? string.Empty
            };

            if (_state.Logs == null) _state.Logs = new List<SmsLogEntry>();
            _state.Logs.Insert(0, entry);
            if (_state.Logs.Count > 250)
            {
                _state.Logs.RemoveAt(_state.Logs.Count - 1);
            }

            _logs.Insert(0, entry);
            if (_logs.Count > 250)
            {
                _logs.RemoveAt(_logs.Count - 1);
            }

            _storageService.SaveState(_state);
        }

        private void RefreshLogsCollection()
        {
            _logs.Clear();
            if (_state != null && _state.Logs != null)
            {
                for (int i = 0; i < _state.Logs.Count; i++)
                {
                    _logs.Add(_state.Logs[i]);
                }
            }
        }

        private void LogsGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            SmsLogEntry entry = LogsGrid.SelectedItem as SmsLogEntry;
            LogRawJsonBox.Text = entry != null ? entry.RawResponse : string.Empty;
        }

        private void ClearLogs_Click(object sender, RoutedEventArgs e)
        {
            _state.Logs.Clear();
            _logs.Clear();
            LogRawJsonBox.Text = string.Empty;
            _storageService.SaveState(_state);
        }

        // ==================== EXCEL SHARED HELPERS ====================

        private void ImportColumnIntoTextBox(TextBox targetBox, string promptTitle, bool cleanAsPhone)
        {
            OpenFileDialog dlg = CreateExcelOpenDialog("انتخاب فایل اکسل یا CSV");
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                ExcelTableData table = ExcelImportExportService.ReadTable(dlg.FileName);
                if (table.Rows.Count == 0)
                {
                    SetStatus("فایل انتخاب‌شده خالی است.", false, null);
                    return;
                }

                int colIndex = 0;
                if (table.Headers.Count > 1)
                {
                    ColumnPickerWindow picker = new ColumnPickerWindow(table, promptTitle);
                    picker.Owner = this;
                    if (picker.ShowDialog() != true) return;
                    colIndex = picker.SelectedColumnIndex;
                }

                List<string> existing = cleanAsPhone
                    ? PersianUtils.ParsePhoneNumbers(targetBox.Text, true)
                    : PersianUtils.ParseTokens(targetBox.Text, true);

                HashSet<string> seen = new HashSet<string>(existing, StringComparer.Ordinal);
                int added = 0;

                for (int r = 0; r < table.Rows.Count; r++)
                {
                    List<string> row = table.Rows[r];
                    if (colIndex >= row.Count) continue;
                    string rawVal = row[colIndex];
                    string cleaned = cleanAsPhone
                        ? PersianUtils.CleanPhoneNumber(rawVal)
                        : PersianUtils.NormalizeDigits(rawVal).Trim();

                    if (!string.IsNullOrEmpty(cleaned) && seen.Add(cleaned))
                    {
                        existing.Add(cleaned);
                        added++;
                    }
                }

                targetBox.Text = string.Join(", ", existing);
                SaveStateNow();
                SetStatus(string.Format("{0} مورد جدید از فایل اکسل وارد شد (مجموع: {1}).", added, existing.Count), true, null);
            }
            catch (Exception ex)
            {
                SetStatus("خطا در خواندن فایل اکسل: " + ex.Message, false, null);
            }
        }

        private static OpenFileDialog CreateExcelOpenDialog(string title)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Title = title;
            dlg.Filter = "فایل‌های اکسل و CSV (*.xlsx;*.csv;*.xls;*.txt)|*.xlsx;*.csv;*.xls;*.txt|همه فایل‌ها (*.*)|*.*";
            return dlg;
        }

        private void SaveSampleExcel(string defaultFileName, List<List<string>> rows)
        {
            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Title = "ذخیره فایل نمونه اکسل";
            dlg.FileName = defaultFileName;
            dlg.Filter = "Excel Workbook (*.xlsx)|*.xlsx";
            if (dlg.ShowDialog(this) != true) return;

            try
            {
                ExcelImportExportService.WriteSampleXlsx(dlg.FileName, rows);
                SetStatus("فایل نمونه اکسل ذخیره شد: " + dlg.FileName, true, null);
            }
            catch (Exception ex)
            {
                SetStatus("خطا در ذخیره فایل نمونه: " + ex.Message, false, null);
            }
        }

        // ==================== UI UTILITY HELPERS ====================

        private void UpdateCreditDisplays()
        {
            string sms = string.IsNullOrWhiteSpace(_state.LastSmsCredit) ? "-" : _state.LastSmsCredit;
            string rial = string.IsNullOrWhiteSpace(_state.LastRialCredit) ? "-" : _state.LastRialCredit;
            string updated = string.IsNullOrWhiteSpace(_state.LastCreditUpdatedAt) ? "-" : _state.LastCreditUpdatedAt;

            HeaderSmsCreditText.Text = sms;
            HeaderRialCreditText.Text = rial;
            DashSmsCreditText.Text = sms;
            DashRialCreditText.Text = rial;
            CreditPageSmsText.Text = sms;
            CreditPageRialText.Text = rial;
            CreditLastUpdatedText.Text = "آخرین بروزرسانی: " + updated;

            string tomanText = "معادل تومان: -";
            string digits = PersianUtils.CleanPhoneNumber(rial);
            decimal rialNum;
            if (!string.IsNullOrEmpty(digits) && decimal.TryParse(digits, NumberStyles.Any, CultureInfo.InvariantCulture, out rialNum))
            {
                tomanText = "معادل تومان: " + PersianUtils.FormatNumber(Math.Floor(rialNum / 10m)) + " تومان";
            }
            DashTomanText.Text = tomanText;
            CreditPageTomanText.Text = tomanText;
        }

        private void UpdateSidebarSummary()
        {
            string user = string.IsNullOrWhiteSpace(_state.Username) ? "تنظیم نشده" : _state.Username;
            SidebarUserLabel.Text = "کاربر: " + user;

            int pending = 0;
            if (_state.ScheduledJobs != null)
            {
                for (int i = 0; i < _state.ScheduledJobs.Count; i++)
                {
                    if (_state.ScheduledJobs[i].Status == "Pending") pending++;
                }
            }
            SidebarJobsBadge.Text = string.Format("صف زماندار: {0} پیامک در انتظار", pending);
            DashPendingJobsText.Text = pending.ToString(CultureInfo.InvariantCulture);
            DashTemplatesCountText.Text = _allTemplates.Count.ToString(CultureInfo.InvariantCulture);
        }

        private static void UpdateCharCounter(string text, TextBlock target)
        {
            bool isUnicode;
            int chars, parts;
            PersianUtils.CalculateSmsParts(text, out isUnicode, out chars, out parts);
            string lang = chars == 0 ? "-" : (isUnicode ? "فارسی/یونیکد" : "انگلیسی");
            target.Text = string.Format("{0} کاراکتر | {1} صفحه پیامک ({2})", chars, parts, lang);
        }

        private static void UpdateDestCount(string raw, TextBlock target)
        {
            int count = PersianUtils.ParsePhoneNumbers(raw, true).Count;
            target.Text = string.Format("{0} شماره یکتا", count);
        }

        private void SetBusy(bool isBusy, string message)
        {
            BusyProgressBar.Visibility = isBusy ? Visibility.Visible : Visibility.Collapsed;
            if (isBusy && !string.IsNullOrEmpty(message))
            {
                StatusDot.Background = (Brush)FindResource("PrimaryBrush");
                StatusMessageText.Text = message;
                CopyLastResultBtn.Visibility = Visibility.Collapsed;
            }
        }

        private void SetStatus(string message, bool isSuccess, string copyableText)
        {
            StatusDot.Background = isSuccess
                ? (Brush)FindResource("EmeraldBrush")
                : (Brush)FindResource("DangerBrush");
            StatusMessageText.Text = message ?? string.Empty;
            _lastCopyableResult = copyableText;
            CopyLastResultBtn.Visibility = string.IsNullOrWhiteSpace(copyableText) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void CopyLastResultBtn_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(_lastCopyableResult))
            {
                Clipboard.SetText(_lastCopyableResult);
                StatusMessageText.Text = "مقدار در کلیپ‌بورد کپی شد.";
            }
        }

        private static void SelectComboByTag(ComboBox combo, int tagVal)
        {
            string target = tagVal.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < combo.Items.Count; i++)
            {
                ComboBoxItem item = combo.Items[i] as ComboBoxItem;
                if (item != null && item.Tag != null && item.Tag.ToString() == target)
                {
                    combo.SelectedIndex = i;
                    return;
                }
            }
        }

        private static int GetSelectedComboTagInt(ComboBox combo, int fallback)
        {
            ComboBoxItem item = combo.SelectedItem as ComboBoxItem;
            if (item == null || item.Tag == null) return fallback;
            int val;
            if (int.TryParse(item.Tag.ToString(), out val)) return val;
            return fallback;
        }

        private static DateTime ParseIsoOrDefault(string iso, DateTime fallback)
        {
            if (string.IsNullOrWhiteSpace(iso)) return fallback;
            DateTime dt;
            if (DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out dt))
            {
                return dt;
            }
            return fallback;
        }

        private void SetPersianDateBoxes(DateTime dt, TextBox yearBox, TextBox monthBox, TextBox dayBox, TextBox hourBox, TextBox minuteBox, TextBlock previewText)
        {
            int y, m, d;
            PersianUtils.GetPersianDateParts(dt, out y, out m, out d);
            bool prev = _isLoadingUi;
            _isLoadingUi = true;
            yearBox.Text = y.ToString("0000", CultureInfo.InvariantCulture);
            monthBox.Text = m.ToString("00", CultureInfo.InvariantCulture);
            dayBox.Text = d.ToString("00", CultureInfo.InvariantCulture);
            hourBox.Text = dt.Hour.ToString("00", CultureInfo.InvariantCulture);
            minuteBox.Text = dt.Minute.ToString("00", CultureInfo.InvariantCulture);
            _isLoadingUi = prev;
            UpdatePersianDatePreview(yearBox, monthBox, dayBox, hourBox, minuteBox, previewText);
        }

        private static bool TryReadPersianDateBoxes(TextBox yearBox, TextBox monthBox, TextBox dayBox, TextBox hourBox, TextBox minuteBox, out DateTime result)
        {
            result = DateTime.Now;
            int y, m, d, hh, mm;
            if (!int.TryParse(PersianUtils.NormalizeDigits(yearBox.Text ?? string.Empty).Trim(), out y)) return false;
            if (!int.TryParse(PersianUtils.NormalizeDigits(monthBox.Text ?? string.Empty).Trim(), out m)) return false;
            if (!int.TryParse(PersianUtils.NormalizeDigits(dayBox.Text ?? string.Empty).Trim(), out d)) return false;
            if (!int.TryParse(PersianUtils.NormalizeDigits(hourBox.Text ?? string.Empty).Trim(), out hh)) return false;
            if (!int.TryParse(PersianUtils.NormalizeDigits(minuteBox.Text ?? string.Empty).Trim(), out mm)) return false;
            return PersianUtils.TryCreateFromPersian(y, m, d, hh, mm, out result);
        }

        private static void UpdatePersianDatePreview(TextBox yearBox, TextBox monthBox, TextBox dayBox, TextBox hourBox, TextBox minuteBox, TextBlock previewText)
        {
            DateTime dt;
            if (TryReadPersianDateBoxes(yearBox, monthBox, dayBox, hourBox, minuteBox, out dt))
            {
                previewText.Text = string.Format("معادل میلادی: {0:yyyy-MM-dd HH:mm}", dt);
                previewText.Foreground = new SolidColorBrush(Color.FromRgb(79, 70, 229));
            }
            else
            {
                previewText.Text = "تاریخ یا ساعت واردشده نامعتبر است";
                previewText.Foreground = new SolidColorBrush(Color.FromRgb(239, 68, 68));
            }
        }

        private void ApplyQuickSchedulePreset(Button btn, TextBox yearBox, TextBox monthBox, TextBox dayBox, TextBox hourBox, TextBox minuteBox, TextBlock previewText)
        {
            if (btn == null || btn.Tag == null) return;
            string tag = btn.Tag.ToString();
            DateTime target;
            if (tag == "TOMORROW9")
            {
                DateTime tomorrow = DateTime.Now.AddDays(1);
                target = new DateTime(tomorrow.Year, tomorrow.Month, tomorrow.Day, 9, 0, 0);
            }
            else
            {
                int mins;
                if (!int.TryParse(tag, out mins)) mins = 10;
                target = DateTime.Now.AddMinutes(mins);
            }
            SetPersianDateBoxes(target, yearBox, monthBox, dayBox, hourBox, minuteBox, previewText);
            ScheduleAutoSave();
        }
    }
}
