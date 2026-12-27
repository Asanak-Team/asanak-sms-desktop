using System;
using System.Collections.Generic;
using AsanakSmsPanel.Services;

namespace AsanakSmsPanel.Models
{
    public class ScheduledSmsJob
    {
        public string Id { get; set; }
        public bool IsGroup { get; set; }
        public string Title { get; set; }
        public string Source { get; set; }
        public string Destinations { get; set; }
        public string Message { get; set; }
        public int BlacklistMode { get; set; }
        public DateTime ScheduledAtLocal { get; set; }
        public DateTime CreatedAtLocal { get; set; }
        public string Status { get; set; }
        public string ResultSummary { get; set; }
        public string MessageIds { get; set; }

        public ScheduledSmsJob()
        {
            Id = Guid.NewGuid().ToString("N").Substring(0, 8).ToUpperInvariant();
            Title = string.Empty;
            Source = string.Empty;
            Destinations = string.Empty;
            Message = string.Empty;
            BlacklistMode = -1;
            Status = "Pending";
            ResultSummary = string.Empty;
            MessageIds = string.Empty;
        }

        public string TypeLabel
        {
            get { return IsGroup ? "گروهی زماندار" : "تکی زماندار"; }
        }

        public string ScheduledPersianTime
        {
            get { return PersianUtils.FormatPersianDateTime(ScheduledAtLocal); }
        }

        public string StatusLabel
        {
            get
            {
                if (Status == "Pending") return "در انتظار ارسال";
                if (Status == "Running") return "در حال ارسال...";
                if (Status == "Sent") return "ارسال موفق";
                if (Status == "Failed") return "ناموفق";
                if (Status == "Cancelled") return "لغو شده";
                return Status;
            }
        }

        public int DestinationCount
        {
            get { return PersianUtils.ParsePhoneNumbers(Destinations, false).Count; }
        }
    }

    public class SmsLogEntry
    {
        public string Timestamp { get; set; }
        public string Operation { get; set; }
        public bool IsSuccess { get; set; }
        public string Summary { get; set; }
        public string RawResponse { get; set; }

        public string StatusIcon
        {
            get { return IsSuccess ? "موفق" : "خطا"; }
        }
    }

    public class AppState
    {
        public string BaseUrl { get; set; }
        public string Username { get; set; }
        public string EncryptedPassword { get; set; }
        public string DefaultSource { get; set; }
        public int DefaultBlacklistMode { get; set; }

        public string SingleSource { get; set; }
        public string SingleDestination { get; set; }
        public string SingleMessage { get; set; }
        public int SingleBlacklistMode { get; set; }

        public string GroupSource { get; set; }
        public string GroupDestinations { get; set; }
        public string GroupMessage { get; set; }
        public int GroupBlacklistMode { get; set; }

        public List<P2pMessageRow> P2pRows { get; set; }

        public string SchedSingleSource { get; set; }
        public string SchedSingleDestination { get; set; }
        public string SchedSingleMessage { get; set; }
        public int SchedSingleBlacklistMode { get; set; }
        public string SchedSingleDateTimeIso { get; set; }

        public string SchedGroupSource { get; set; }
        public string SchedGroupDestinations { get; set; }
        public string SchedGroupMessage { get; set; }
        public int SchedGroupBlacklistMode { get; set; }
        public string SchedGroupDateTimeIso { get; set; }

        public string TemplateIdInput { get; set; }
        public string TemplateDestination { get; set; }
        public List<string> TemplateParameters { get; set; }
        public int TemplateBlacklistMode { get; set; }

        public string StatusMsgIdsInput { get; set; }

        public string LastSmsCredit { get; set; }
        public string LastRialCredit { get; set; }
        public string LastCreditUpdatedAt { get; set; }

        public List<TemplateListItem> CachedTemplates { get; set; }
        public List<ScheduledSmsJob> ScheduledJobs { get; set; }
        public List<SmsLogEntry> Logs { get; set; }

        public AppState()
        {
            BaseUrl = "https://sms.asanak.ir/webservice";
            Username = string.Empty;
            EncryptedPassword = string.Empty;
            DefaultSource = string.Empty;
            DefaultBlacklistMode = -1;

            SingleSource = string.Empty;
            SingleDestination = string.Empty;
            SingleMessage = string.Empty;
            SingleBlacklistMode = -1;

            GroupSource = string.Empty;
            GroupDestinations = string.Empty;
            GroupMessage = string.Empty;
            GroupBlacklistMode = -1;

            P2pRows = new List<P2pMessageRow>();

            SchedSingleSource = string.Empty;
            SchedSingleDestination = string.Empty;
            SchedSingleMessage = string.Empty;
            SchedSingleBlacklistMode = -1;
            SchedSingleDateTimeIso = string.Empty;

            SchedGroupSource = string.Empty;
            SchedGroupDestinations = string.Empty;
            SchedGroupMessage = string.Empty;
            SchedGroupBlacklistMode = -1;
            SchedGroupDateTimeIso = string.Empty;

            TemplateIdInput = string.Empty;
            TemplateDestination = string.Empty;
            TemplateParameters = new List<string>();
            TemplateBlacklistMode = -1;

            StatusMsgIdsInput = string.Empty;

            LastSmsCredit = "-";
            LastRialCredit = "-";
            LastCreditUpdatedAt = "هنوز دریافت نشده";

            CachedTemplates = new List<TemplateListItem>();
            ScheduledJobs = new List<ScheduledSmsJob>();
            Logs = new List<SmsLogEntry>();
        }
    }
}
