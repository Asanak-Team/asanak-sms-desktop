using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using AsanakSmsPanel.Models;

namespace AsanakSmsPanel.Services
{
    public class AsanakApiClient
    {
        private static readonly HttpClient SharedHttpClient;
        private readonly JavaScriptSerializer _serializer;

        static AsanakApiClient()
        {
            try
            {
                // Enforce TLS 1.2 for Windows 7 SP1+ compatibility with HTTPS endpoints
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)768 | SecurityProtocolType.Tls;
            }
            catch
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls;
            }

            SharedHttpClient = new HttpClient();
            SharedHttpClient.Timeout = TimeSpan.FromSeconds(45);
            SharedHttpClient.DefaultRequestHeaders.Accept.Add(new System.Net.Http.Headers.MediaTypeWithQualityHeaderValue("application/json"));
        }

        public AsanakApiClient()
        {
            _serializer = new JavaScriptSerializer();
            _serializer.MaxJsonLength = int.MaxValue;
        }

        public Task<AsanakApiResult<List<long>>> SendSmsAsync(
            string baseUrl,
            string username,
            string password,
            string source,
            string destination,
            string message,
            int? sendToBlacklist)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;
            payload["source"] = source ?? string.Empty;
            payload["destination"] = destination ?? string.Empty;
            payload["message"] = message ?? string.Empty;
            if (sendToBlacklist.HasValue)
            {
                payload["send_to_blacklist"] = sendToBlacklist.Value;
            }

            return PostAndParseAsync<List<long>>(baseUrl, "/v2rest/sendsms", payload, ParseLongListData);
        }

        public Task<AsanakApiResult<List<long>>> SendTemplateSmsAsync(
        string baseUrl,
        string username,
        string password,
        int templateId,
        string destination,
        Dictionary<string, string> parameters,
        int? sendToBlacklist)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;
            payload["template_id"] = templateId.ToString(CultureInfo.InvariantCulture);
            payload["destination"] = destination ?? string.Empty;
            payload["parameters"] = parameters ?? new Dictionary<string, string>();
            payload["send_to_blacklist"] = sendToBlacklist.HasValue
                ? sendToBlacklist.Value.ToString(CultureInfo.InvariantCulture)
                : string.Empty;
        
            return PostAndParseAsync<List<long>>(baseUrl, "/v2rest/template", payload, ParseLongListData);
        }

        public Task<AsanakApiResult<List<P2pSendResultItem>>> SendP2pSmsAsync(
            string baseUrl,
            string username,
            string password,
            List<P2pMessageRow> rows)
        {
            List<Dictionary<string, object>> dataList = new List<Dictionary<string, object>>();
            if (rows != null)
            {
                for (int i = 0; i < rows.Count; i++)
                {
                    P2pMessageRow row = rows[i];
                    Dictionary<string, object> item = new Dictionary<string, object>();
                    item["source"] = row.Source ?? string.Empty;
                    item["destination"] = row.Destination ?? string.Empty;
                    item["message"] = row.Message ?? string.Empty;
                    if (!string.IsNullOrWhiteSpace(row.SendToBlacklist))
                    {
                        string b = row.SendToBlacklist.Trim();
                        if (b == "0" || b == "1")
                        {
                            item["send_to_blacklist"] = b;
                        }
                    }
                    dataList.Add(item);
                }
            }

            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;
            payload["data"] = dataList.ToArray();

            return PostAndParseAsync<List<P2pSendResultItem>>(baseUrl, "/v2rest/p2psendsms", payload, ParseP2pResults);
        }

        public Task<AsanakApiResult<List<MsgStatusItem>>> GetMsgStatusAsync(
            string baseUrl,
            string username,
            string password,
            string msgId)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;
            payload["msgid"] = msgId ?? string.Empty;

            return PostAndParseAsync<List<MsgStatusItem>>(baseUrl, "/v2rest/msgstatus", payload, ParseMsgStatusList);
        }

        public Task<AsanakApiResult<List<TemplateListItem>>> GetTemplateListAsync(
            string baseUrl,
            string username,
            string password)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;

            return PostAndParseAsync<List<TemplateListItem>>(baseUrl, "/v2rest/templatelist", payload, ParseTemplateList);
        }

        public Task<AsanakApiResult<decimal>> GetCreditAsync(
            string baseUrl,
            string username,
            string password)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;

            return PostAndParseAsync<decimal>(baseUrl, "/v2rest/getcredit", payload, ParseCreditData);
        }

        public Task<AsanakApiResult<decimal>> GetRialCreditAsync(
            string baseUrl,
            string username,
            string password)
        {
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["username"] = username ?? string.Empty;
            payload["password"] = password ?? string.Empty;

            return PostAndParseAsync<decimal>(baseUrl, "/v2rest/getrialcredit", payload, ParseCreditData);
        }

        private async Task<AsanakApiResult<T>> PostAndParseAsync<T>(
            string baseUrl,
            string relativePath,
            Dictionary<string, object> payload,
            Func<object, T> dataParser)
        {
            AsanakApiResult<T> result = new AsanakApiResult<T>();
            string normalizedBase = string.IsNullOrWhiteSpace(baseUrl)
                ? "https://sms.asanak.ir/webservice"
                : baseUrl.Trim().TrimEnd('/');
            string url = normalizedBase + relativePath;

            try
            {
                string jsonBody = _serializer.Serialize(payload);
                using (StringContent content = new StringContent(jsonBody, Encoding.UTF8, "application/json"))
                {
                    using (HttpResponseMessage response = await SharedHttpClient.PostAsync(url, content).ConfigureAwait(false))
                    {
                        result.HttpStatusCode = (int)response.StatusCode;
                        string raw = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        result.RawJson = raw;

                        if (!string.IsNullOrWhiteSpace(raw))
                        {
                            ParseResponseEnvelope(raw, result, dataParser);
                        }

                        result.IsSuccess = response.IsSuccessStatusCode && (result.MetaStatus == 200 || result.MetaStatus == 0);
                        if (response.IsSuccessStatusCode && result.MetaStatus == 200)
                        {
                            result.IsSuccess = true;
                        }
                        else if (result.MetaStatus != 200 && result.MetaStatus != 0)
                        {
                            result.IsSuccess = false;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                result.IsSuccess = false;
                result.HttpStatusCode = 0;
                result.ErrorDetail = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
            }

            return result;
        }

        private void ParseResponseEnvelope<T>(string rawJson, AsanakApiResult<T> result, Func<object, T> dataParser)
        {
            try
            {
                object rootObj = _serializer.DeserializeObject(rawJson);
                Dictionary<string, object> root = rootObj as Dictionary<string, object>;
                if (root == null)
                {
                    result.ErrorDetail = "پاسخ دریافتی ساختار JSON معتبر ندارد.";
                    return;
                }

                if (root.ContainsKey("meta"))
                {
                    Dictionary<string, object> meta = root["meta"] as Dictionary<string, object>;
                    if (meta != null)
                    {
                        if (meta.ContainsKey("status"))
                        {
                            result.MetaStatus = ToInt(meta["status"], 0);
                        }
                        if (meta.ContainsKey("message"))
                        {
                            result.MetaMessage = Convert.ToString(meta["message"], CultureInfo.InvariantCulture);
                        }
                    }
                }

                if (root.ContainsKey("data") && dataParser != null)
                {
                    result.Data = dataParser(root["data"]);
                }
            }
            catch (Exception ex)
            {
                result.ErrorDetail = "خطا در پردازش پاسخ JSON: " + ex.Message;
            }
        }

        private static List<long> ParseLongListData(object dataObj)
        {
            List<long> list = new List<long>();
            IEnumerable enumerable = dataObj as IEnumerable;
            if (enumerable == null || dataObj is string || dataObj is IDictionary)
            {
                return list;
            }
            foreach (object item in enumerable)
            {
                long val = ToLong(item, -1);
                if (val >= 0)
                {
                    list.Add(val);
                }
            }
            return list;
        }

        private static List<P2pSendResultItem> ParseP2pResults(object dataObj)
        {
            List<P2pSendResultItem> list = new List<P2pSendResultItem>();
            if (dataObj == null)
            {
                return list;
            }

            Dictionary<string, object> singleDict = dataObj as Dictionary<string, object>;
            if (singleDict != null)
            {
                list.Add(ParseSingleP2pResult(singleDict, 1));
                return list;
            }

            IEnumerable enumerable = dataObj as IEnumerable;
            if (enumerable != null && !(dataObj is string))
            {
                int idx = 1;
                foreach (object item in enumerable)
                {
                    Dictionary<string, object> d = item as Dictionary<string, object>;
                    if (d != null)
                    {
                        list.Add(ParseSingleP2pResult(d, idx));
                        idx++;
                    }
                }
            }
            return list;
        }

        private static P2pSendResultItem ParseSingleP2pResult(Dictionary<string, object> dict, int index)
        {
            P2pSendResultItem res = new P2pSendResultItem();
            res.RowIndex = index;
            if (dict.ContainsKey("error"))
            {
                res.Error = ToInt(dict["error"], 0);
            }
            if (dict.ContainsKey("description"))
            {
                res.Description = Convert.ToString(dict["description"], CultureInfo.InvariantCulture);
            }
            if (dict.ContainsKey("messageId"))
            {
                object msgIdObj = dict["messageId"];
                IEnumerable ids = msgIdObj as IEnumerable;
                if (ids != null && !(msgIdObj is string))
                {
                    foreach (object id in ids)
                    {
                        long v = ToLong(id, -1);
                        if (v >= 0) res.MessageIds.Add(v);
                    }
                }
                else
                {
                    long singleId = ToLong(msgIdObj, -1);
                    if (singleId >= 0) res.MessageIds.Add(singleId);
                }
            }
            return res;
        }

        private static List<MsgStatusItem> ParseMsgStatusList(object dataObj)
        {
            List<MsgStatusItem> list = new List<MsgStatusItem>();
            IEnumerable enumerable = dataObj as IEnumerable;
            if (enumerable == null || dataObj is string || dataObj is IDictionary)
            {
                return list;
            }
            foreach (object obj in enumerable)
            {
                Dictionary<string, object> dict = obj as Dictionary<string, object>;
                if (dict == null) continue;
                MsgStatusItem item = new MsgStatusItem();
                item.MsgID = GetDictString(dict, "MsgID", "msgid", "msgId");
                item.Status = GetDictString(dict, "Status", "status");
                item.SendTime = GetDictString(dict, "SendTime", "sendTime", "send_time");
                item.DeliverTime = GetDictString(dict, "DeliverTime", "deliverTime", "deliver_time");
                list.Add(item);
            }
            return list;
        }

        private static List<TemplateListItem> ParseTemplateList(object dataObj)
        {
            List<TemplateListItem> list = new List<TemplateListItem>();
            IEnumerable enumerable = dataObj as IEnumerable;
            if (enumerable == null || dataObj is string || dataObj is IDictionary)
            {
                return list;
            }
            foreach (object obj in enumerable)
            {
                Dictionary<string, object> dict = obj as Dictionary<string, object>;
                if (dict == null) continue;
                TemplateListItem item = new TemplateListItem();
                if (dict.ContainsKey("id")) item.Id = ToInt(dict["id"], 0);
                item.Template = GetDictString(dict, "template", "Template", "text");
                list.Add(item);
            }
            return list;
        }

        private static decimal ParseCreditData(object dataObj)
        {
            Dictionary<string, object> dict = dataObj as Dictionary<string, object>;
            if (dict != null && dict.ContainsKey("credit"))
            {
                return ToDecimal(dict["credit"], 0m);
            }
            return ToDecimal(dataObj, 0m);
        }

        private static string GetDictString(Dictionary<string, object> dict, params string[] keys)
        {
            for (int i = 0; i < keys.Length; i++)
            {
                if (dict.ContainsKey(keys[i]) && dict[keys[i]] != null)
                {
                    return Convert.ToString(dict[keys[i]], CultureInfo.InvariantCulture);
                }
            }
            return string.Empty;
        }

        private static int ToInt(object obj, int fallback)
        {
            if (obj == null) return fallback;
            int val;
            if (int.TryParse(Convert.ToString(obj, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out val))
            {
                return val;
            }
            return fallback;
        }

        private static long ToLong(object obj, long fallback)
        {
            if (obj == null) return fallback;
            long val;
            if (long.TryParse(Convert.ToString(obj, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out val))
            {
                return val;
            }
            return fallback;
        }

        private static decimal ToDecimal(object obj, decimal fallback)
        {
            if (obj == null) return fallback;
            decimal val;
            if (decimal.TryParse(Convert.ToString(obj, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out val))
            {
                return val;
            }
            return fallback;
        }
    }
}
