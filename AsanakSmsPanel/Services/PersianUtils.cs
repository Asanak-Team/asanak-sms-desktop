using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace AsanakSmsPanel.Services
{
    public static class PersianUtils
    {
        private static readonly PersianCalendar PersianCal = new PersianCalendar();

        public static string NormalizeDigits(string input)
        {
            if (string.IsNullOrEmpty(input))
            {
                return string.Empty;
            }
            StringBuilder sb = new StringBuilder(input.Length);
            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c >= '\u06F0' && c <= '\u06F9')
                {
                    sb.Append((char)('0' + (c - '\u06F0')));
                }
                else if (c >= '\u0660' && c <= '\u0669')
                {
                    sb.Append((char)('0' + (c - '\u0660')));
                }
                else
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static string CleanPhoneNumber(string raw)
        {
            if (string.IsNullOrEmpty(raw))
            {
                return string.Empty;
            }
            string normalized = NormalizeDigits(raw).Trim();
            StringBuilder sb = new StringBuilder(normalized.Length);
            for (int i = 0; i < normalized.Length; i++)
            {
                char c = normalized[i];
                if (char.IsDigit(c))
                {
                    sb.Append(c);
                }
            }
            return sb.ToString();
        }

        public static List<string> ParsePhoneNumbers(string raw, bool deduplicate)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return result;
            }

            HashSet<string> seen = deduplicate ? new HashSet<string>(StringComparer.Ordinal) : null;
            char[] separators = new char[] { ',', '،', ';', '\r', '\n', '\t', ' ' };
            string[] parts = raw.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string cleaned = CleanPhoneNumber(parts[i]);
                if (string.IsNullOrEmpty(cleaned))
                {
                    continue;
                }
                if (seen != null)
                {
                    if (seen.Add(cleaned))
                    {
                        result.Add(cleaned);
                    }
                }
                else
                {
                    result.Add(cleaned);
                }
            }
            return result;
        }

        public static List<string> ParseTokens(string raw, bool deduplicate)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return result;
            }
            HashSet<string> seen = deduplicate ? new HashSet<string>(StringComparer.Ordinal) : null;
            char[] separators = new char[] { ',', '،', ';', '\r', '\n', '\t', ' ' };
            string[] parts = raw.Split(separators, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                string token = NormalizeDigits(parts[i]).Trim();
                if (string.IsNullOrEmpty(token))
                {
                    continue;
                }
                if (seen != null)
                {
                    if (seen.Add(token))
                    {
                        result.Add(token);
                    }
                }
                else
                {
                    result.Add(token);
                }
            }
            return result;
        }

        public static string FormatPersianDateTime(DateTime dt)
        {
            if (dt == DateTime.MinValue)
            {
                return "-";
            }
            try
            {
                int y = PersianCal.GetYear(dt);
                int m = PersianCal.GetMonth(dt);
                int d = PersianCal.GetDayOfMonth(dt);
                return string.Format("{0:0000}/{1:00}/{2:00} {3:00}:{4:00}", y, m, d, dt.Hour, dt.Minute);
            }
            catch
            {
                return dt.ToString("yyyy-MM-dd HH:mm");
            }
        }

        public static string FormatPersianDateTimeWithSeconds(DateTime dt)
        {
            try
            {
                int y = PersianCal.GetYear(dt);
                int m = PersianCal.GetMonth(dt);
                int d = PersianCal.GetDayOfMonth(dt);
                return string.Format("{0:0000}/{1:00}/{2:00} {3:00}:{4:00}:{5:00}", y, m, d, dt.Hour, dt.Minute, dt.Second);
            }
            catch
            {
                return dt.ToString("yyyy-MM-dd HH:mm:ss");
            }
        }

        public static void GetPersianDateParts(DateTime dt, out int year, out int month, out int day)
        {
            year = PersianCal.GetYear(dt);
            month = PersianCal.GetMonth(dt);
            day = PersianCal.GetDayOfMonth(dt);
        }

        public static bool TryCreateFromPersian(int year, int month, int day, int hour, int minute, out DateTime result)
        {
            result = DateTime.Now;
            try
            {
                if (year < 1300 || year > 1500 || month < 1 || month > 12 || day < 1 || day > 31 || hour < 0 || hour > 23 || minute < 0 || minute > 59)
                {
                    return false;
                }
                int maxDay = PersianCal.GetDaysInMonth(year, month);
                if (day > maxDay)
                {
                    return false;
                }
                result = PersianCal.ToDateTime(year, month, day, hour, minute, 0, 0);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void CalculateSmsParts(string text, out bool isUnicode, out int charCount, out int partCount)
        {
            if (string.IsNullOrEmpty(text))
            {
                isUnicode = false;
                charCount = 0;
                partCount = 0;
                return;
            }

            charCount = text.Length;
            isUnicode = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] > 127)
                {
                    isUnicode = true;
                    break;
                }
            }

            int singleLimit = isUnicode ? 70 : 160;
            int multiLimit = isUnicode ? 67 : 153;

            if (charCount <= singleLimit)
            {
                partCount = 1;
            }
            else
            {
                partCount = (int)Math.Ceiling((double)charCount / multiLimit);
            }
        }

        public static string FormatNumber(long value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }

        public static string FormatNumber(decimal value)
        {
            return value.ToString("N0", CultureInfo.InvariantCulture);
        }
    }
}
