using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace AsanakSmsPanel.Models
{
    public class AsanakApiResult<T>
    {
        public int HttpStatusCode { get; set; }
        public bool IsSuccess { get; set; }
        public int MetaStatus { get; set; }
        public string MetaMessage { get; set; }
        public T Data { get; set; }
        public string RawJson { get; set; }
        public string ErrorDetail { get; set; }

        public string GetFriendlyMessage()
        {
            if (IsSuccess)
            {
                return string.IsNullOrEmpty(MetaMessage) ? "عملیات با موفقیت انجام شد." : MetaMessage;
            }

            string persianHint = MapErrorCode(MetaStatus, HttpStatusCode);
            if (!string.IsNullOrEmpty(MetaMessage))
            {
                return string.Format("{0} ({1})", persianHint, MetaMessage);
            }
            if (!string.IsNullOrEmpty(ErrorDetail))
            {
                return string.Format("{0}: {1}", persianHint, ErrorDetail);
            }
            return persianHint;
        }

        private static string MapErrorCode(int metaStatus, int httpStatus)
        {
            switch (metaStatus)
            {
                case 1001: return "قالب انتخاب‌شده معتبر یا فعال نیست";
                case 1002: return "شماره فرستنده (مبدا) فعال یا معتبر نیست";
                case 1003: return "شناسه پیامک نامعتبر است";
                case 1004: return "خطای داخلی سرور در ارسال پیامک";
                case 1006: return "اعتبار حساب کافی نیست";
                case 1008: return "پارامترهای ارسالی نامعتبر است";
                case 1009:
                case 1012: return "نام کاربری یا رمز عبور وب‌سروس نامعتبر است";
                case 404: return "قالبی یافت نشد";
                case 500: return "خطای داخلی سرور وب‌سروس";
            }

            switch (httpStatus)
            {
                case 401: return "احراز هویت ناموفق (نام کاربری یا رمز عبور اشتباه است)";
                case 402: return "اعتبار کافی نیست";
                case 403: return "دسترسی غیرمجاز یا قالب غیرفعال";
                case 404: return "موردی یافت نشد";
                case 406: return "درخواست نامعتبر";
                case 400: return "خطا در مقادیر ورودی";
                case 500: return "خطای سرور آسانک";
                case 0: return "خطا در برقراری ارتباط با سرور";
                default: return string.Format("خطای وب‌سروس (کد HTTP {0} / وضعیت {1})", httpStatus, metaStatus);
            }
        }
    }

    public class P2pMessageRow
    {
        public string Source { get; set; }
        public string Destination { get; set; }
        public string Message { get; set; }
        public string SendToBlacklist { get; set; }

        public P2pMessageRow()
        {
            Source = string.Empty;
            Destination = string.Empty;
            Message = string.Empty;
            SendToBlacklist = string.Empty;
        }
    }

    public class P2pSendResultItem
    {
        public int RowIndex { get; set; }
        public List<long> MessageIds { get; set; }
        public int Error { get; set; }
        public string Description { get; set; }

        public P2pSendResultItem()
        {
            MessageIds = new List<long>();
            Description = string.Empty;
        }

        public string MessageIdsText
        {
            get
            {
                if (MessageIds == null || MessageIds.Count == 0)
                {
                    return "-";
                }
                return string.Join(", ", MessageIds);
            }
        }
    }

    public class MsgStatusItem
    {
        public string MsgID { get; set; }
        public string Status { get; set; }
        public string SendTime { get; set; }
        public string DeliverTime { get; set; }

        public string StatusDescription
        {
            get { return DescribeStatus(Status); }
        }

        public static string DescribeStatus(string status)
        {
            if (string.IsNullOrEmpty(status))
            {
                return "نامشخص";
            }
            string s = status.Trim();
            if (s == "1") return "کد 1 — در صف ارسال";
            if (s == "2") return "کد 2 — ارسال شده به مخابرات";
            if (s == "4") return "کد 4 — در حال ارسال";
            if (s == "6") return "کد 6 — تحویل موفق به گوشی";
            if (s == "7") return "کد 7 — نرسیده به گوشی";
            if (s == "8") return "کد 8 — خطا / لغو شده";
            if (s == "9") return "کد 9 — لیست سیاه مخابرات";
            if (s == "10") return "کد 10 — منقضی شده";
            return "کد " + s;
        }
    }

    public class TemplateListItem
    {
        public int Id { get; set; }
        public string Template { get; set; }

        public TemplateListItem()
        {
            Template = string.Empty;
        }

        public string DisplayTitle
        {
            get
            {
                string preview = Template ?? string.Empty;
                preview = preview.Replace("\r", " ").Replace("\n", " ");
                if (preview.Length > 60)
                {
                    preview = preview.Substring(0, 60) + "...";
                }
                return string.Format("#{0} — {1}", Id, preview);
            }
        }

        public List<string> ExtractPlaceholders()
        {
            List<string> list = new List<string>();
            if (string.IsNullOrEmpty(Template))
            {
                return list;
            }
            MatchCollection matches = Regex.Matches(Template, @"\{\{([^}]+)\}\}");
            foreach (Match m in matches)
            {
                if (m.Groups.Count > 1)
                {
                    string name = m.Groups[1].Value.Trim();
                    if (!list.Contains(name))
                    {
                        list.Add(name);
                    }
                }
            }
            return list;
        }

        public string PlaceholdersSummary
        {
            get
            {
                List<string> p = ExtractPlaceholders();
                if (p.Count == 0) return "بدون پارامتر";
                return string.Join("، ", p);
            }
        }
    }

    public class TemplateBatchRow
    {
        public int RowNumber { get; set; }
        public string Destination { get; set; }
        public List<string> Parameters { get; set; }
        public string Status { get; set; }

        public TemplateBatchRow()
        {
            Destination = string.Empty;
            Parameters = new List<string>();
            Status = "آماده ارسال";
        }

        public string ParametersPreview
        {
            get { return Parameters == null ? string.Empty : string.Join(" | ", Parameters); }
        }
    }
}
