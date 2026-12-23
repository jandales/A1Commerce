using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using A1Commerce.Core.Exceptions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace A1Commerce.BusinessLayer.Implementation.Payments
{
    public sealed class PayPalClient : IPayPalClient
    {
        private const string TokenCacheKey = "paypal:access-token";

        private static readonly HashSet<string> ZeroDecimalCurrencies = new(StringComparer.OrdinalIgnoreCase) { "HUF", "JPY", "TWD" };

        private readonly HttpClient _http;
        private readonly PayPalOptions _options;
        private readonly IMemoryCache _cache;
        private readonly ILogger<PayPalClient> _logger;

        public PayPalClient(HttpClient http, IOptions<PayPalOptions> options, IMemoryCache cache, ILogger<PayPalClient> logger)
        {
            _http = http;
            _options = options.Value;
            _cache = cache;
            _logger = logger;
            _http.BaseAddress = new Uri(_options.BaseUrl);
        }

        public bool IsConfigured => _options.IsConfigured;

        public string ClientId => _options.ClientId;

        public async Task<string> CreateOrderAsync(PayPalOrderInput input, CancellationToken cancellationToken = default)
        {
            return (await CreateCheckoutOrderAsync(input, $"a1-order-{input.OrderId}", cancellationToken)).Id;
        }

        public async Task<PayPalCreatedOrder> CreateCheckoutOrderAsync(PayPalOrderInput input, string requestId, CancellationToken cancellationToken = default)
        {
            var experience = new JsonObject
            {
                ["brand_name"] = input.BrandName.Length > 127 ? input.BrandName[..127] : input.BrandName,
                ["shipping_preference"] = "NO_SHIPPING",
                ["user_action"] = "PAY_NOW"
            };

            if (!string.IsNullOrWhiteSpace(_options.ReturnUrl) && !string.IsNullOrWhiteSpace(_options.CancelUrl))
            {
                experience["return_url"] = _options.ReturnUrl;
                experience["cancel_url"] = _options.CancelUrl;
            }

            var body = new JsonObject
            {
                ["intent"] = "CAPTURE",
                ["purchase_units"] = new JsonArray
                {
                    new JsonObject
                    {
                        ["reference_id"] = input.OrderNumber,
                        ["custom_id"] = input.OrderId.ToString(CultureInfo.InvariantCulture),
                        ["description"] = $"{input.BrandName} order {input.OrderNumber}",
                        ["amount"] = new JsonObject
                        {
                            ["currency_code"] = input.Currency.ToUpperInvariant(),
                            ["value"] = FormatAmount(input.Amount, input.Currency)
                        }
                    }
                },
                ["payment_source"] = new JsonObject
                {
                    ["paypal"] = new JsonObject
                    {
                        ["experience_context"] = experience
                    }
                }
            };

            var json = await SendAsync(HttpMethod.Post, "/v2/checkout/orders", body, requestId, cancellationToken);
            var id = json?["id"]?.GetValue<string>() ?? throw Unexpected("create order", "no order id");
            return new PayPalCreatedOrder(id, ReadApprovalUrl(json));
        }

        public async Task<PayPalCapture> CaptureOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default)
        {
            var path = $"/v2/checkout/orders/{Uri.EscapeDataString(payPalOrderId)}/capture";

            try
            {
                var json = await SendAsync(HttpMethod.Post, path, new JsonObject(), $"a1-capture-{payPalOrderId}", cancellationToken);
                return ReadCapture(json) ?? new PayPalCapture(json?["status"]?.GetValue<string>() ?? "UNKNOWN", null, null, null);
            }
            catch (PayPalHttpException ex) when (ex.Issue == "ORDER_ALREADY_CAPTURED")
            {
                var order = await GetOrderAsync(payPalOrderId, cancellationToken);
                return order?.Capture ?? throw Unexpected("capture", "already captured but no capture found");
            }
            catch (PayPalHttpException ex) when (ex.Issue is "INSTRUMENT_DECLINED" or "PAYER_ACTION_REQUIRED" or "ORDER_NOT_APPROVED" or "TRANSACTION_REFUSED")
            {
                throw new PayPalDeclinedException(ex.Issue);
            }
        }

        public async Task<PayPalOrder?> GetOrderAsync(string payPalOrderId, CancellationToken cancellationToken = default)
        {
            try
            {
                var json = await SendAsync(HttpMethod.Get, $"/v2/checkout/orders/{Uri.EscapeDataString(payPalOrderId)}", null, null, cancellationToken);
                return new PayPalOrder(json?["status"]?.GetValue<string>() ?? "UNKNOWN", ReadCapture(json), ReadApprovalUrl(json));
            }
            catch (PayPalHttpException ex) when (ex.HttpStatus == HttpStatusCode.NotFound)
            {
                return null;
            }
        }

        public async Task RefundCaptureAsync(string captureId, CancellationToken cancellationToken = default)
        {
            await SendAsync(HttpMethod.Post, $"/v2/payments/captures/{Uri.EscapeDataString(captureId)}/refund", new JsonObject(), $"a1-refund-{captureId}", cancellationToken);
        }

        public async Task<PayPalRefund> RefundAsync(string captureId, decimal amount, string currency, string requestId, string? note, CancellationToken cancellationToken = default)
        {
            var body = new JsonObject
            {
                ["amount"] = new JsonObject
                {
                    ["currency_code"] = currency.ToUpperInvariant(),
                    ["value"] = FormatAmount(amount, currency)
                },
                ["custom_id"] = requestId
            };

            if (note != null)
                body["note_to_payer"] = note.Length > 255 ? note[..255] : note;

            var json = await SendAsync(HttpMethod.Post, $"/v2/payments/captures/{Uri.EscapeDataString(captureId)}/refund", body, requestId, cancellationToken);
            var id = json?["id"]?.GetValue<string>() ?? throw Unexpected("refund", "no refund id");
            return new PayPalRefund(id, json["status"]?.GetValue<string>() ?? "PENDING");
        }

        public async Task<bool> VerifyWebhookAsync(PayPalWebhookHeaders headers, string body, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(_options.WebhookId))
            {
                _logger.LogError("A PayPal webhook was refused because PayPal:WebhookId is not configured.");
                return false;
            }

            var fields = new JsonObject
            {
                ["auth_algo"] = headers.AuthAlgorithm,
                ["cert_url"] = headers.CertUrl,
                ["transmission_id"] = headers.TransmissionId,
                ["transmission_sig"] = headers.TransmissionSignature,
                ["transmission_time"] = headers.TransmissionTime,
                ["webhook_id"] = _options.WebhookId
            }.ToJsonString();
            var content = fields[..^1] + ",\"webhook_event\":" + body + "}";

            var json = await SendTextAsync(HttpMethod.Post, "/v1/notifications/verify-webhook-signature", content, null, cancellationToken);
            return json?["verification_status"]?.GetValue<string>() == "SUCCESS";
        }

        public static string FormatAmount(decimal amount, string currency) =>
            ZeroDecimalCurrencies.Contains(currency)
                ? decimal.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)
                : decimal.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);

        private static string? ReadApprovalUrl(JsonNode? order)
        {
            return (order?["links"] as JsonArray)?
                .Where(l => l?["rel"]?.GetValue<string>() is "payer-action" or "approve")
                .Select(l => l?["href"]?.GetValue<string>())
                .FirstOrDefault();
        }

        private static PayPalCapture? ReadCapture(JsonNode? order)
        {
            var capture = order?["purchase_units"]?[0]?["payments"]?["captures"]?[0];

            if (capture == null)
                return null;

            var value = capture["amount"]?["value"]?.GetValue<string>();

            return new PayPalCapture(
                capture["status"]?.GetValue<string>() ?? "UNKNOWN",
                capture["id"]?.GetValue<string>(),
                decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var amount) ? amount : null,
                capture["amount"]?["currency_code"]?.GetValue<string>());
        }

        private async Task<JsonNode?> SendAsync(HttpMethod method, string path, JsonNode? body, string? requestId, CancellationToken cancellationToken)
        {
            return await SendTextAsync(method, path, body?.ToJsonString(), requestId, cancellationToken);
        }

        private async Task<JsonNode?> SendTextAsync(HttpMethod method, string path, string? body, string? requestId, CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync(cancellationToken));

            if (requestId != null)
                request.Headers.Add("PayPal-Request-Id", requestId);

            if (body != null)
                request.Content = new StringContent(body, Encoding.UTF8, "application/json");

            using var response = await _http.SendAsync(request, cancellationToken);
            var text = await response.Content.ReadAsStringAsync(cancellationToken);

            if (response.IsSuccessStatusCode)
                return string.IsNullOrWhiteSpace(text) ? null : JsonNode.Parse(text);

            var issue = ReadIssue(text);

            _logger.LogWarning("PayPal {Method} {Path} returned {Status} ({Issue}), debug id {DebugId}",
                method, path, (int)response.StatusCode, issue ?? "no issue", response.Headers.TryGetValues("Paypal-Debug-Id", out var ids) ? ids.FirstOrDefault() : null);

            throw new PayPalHttpException(response.StatusCode, issue);
        }

        private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
        {
            if (_cache.TryGetValue(TokenCacheKey, out string? cached) && cached != null)
                return cached;

            if (!_options.IsConfigured)
                throw new PaymentProviderException("PayPal is not configured.");

            using var request = new HttpRequestMessage(HttpMethod.Post, "/v1/oauth2/token")
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string> { ["grant_type"] = "client_credentials" })
            };
            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

            using var response = await _http.SendAsync(request, cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogError("PayPal refused the client credentials ({Status}). Check PayPal:ClientId, PayPal:ClientSecret and PayPal:Environment.", (int)response.StatusCode);
                throw new PaymentProviderException("PayPal could not be reached.");
            }

            var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            var token = json?["access_token"]?.GetValue<string>() ?? throw Unexpected("sign in", "no access token");
            var seconds = json["expires_in"]?.GetValue<int>() ?? 300;

            _cache.Set(TokenCacheKey, token, TimeSpan.FromSeconds(Math.Max(60, seconds - 300)));
            return token;
        }

        private static string? ReadIssue(string text)
        {
            try
            {
                var json = JsonNode.Parse(text);
                return json?["details"]?[0]?["issue"]?.GetValue<string>() ?? json?["name"]?.GetValue<string>();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static PaymentProviderException Unexpected(string step, string detail) =>
            new($"PayPal answered {step} unexpectedly: {detail}.");
    }
}
