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
                        ["experience_context"] = new JsonObject
                        {
                            ["brand_name"] = input.BrandName.Length > 127 ? input.BrandName[..127] : input.BrandName,
                            ["shipping_preference"] = "NO_SHIPPING",
                            ["user_action"] = "PAY_NOW"
                        }
                    }
                }
            };

            var json = await SendAsync(HttpMethod.Post, "/v2/checkout/orders", body, $"a1-order-{input.OrderId}", cancellationToken);
            return json?["id"]?.GetValue<string>() ?? throw Unexpected("create order", "no order id");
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
                return new PayPalOrder(json?["status"]?.GetValue<string>() ?? "UNKNOWN", ReadCapture(json));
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

        public static string FormatAmount(decimal amount, string currency) =>
            ZeroDecimalCurrencies.Contains(currency)
                ? decimal.Round(amount, 0, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture)
                : decimal.Round(amount, 2, MidpointRounding.AwayFromZero).ToString("0.00", CultureInfo.InvariantCulture);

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
            using var request = new HttpRequestMessage(method, path);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await GetAccessTokenAsync(cancellationToken));

            if (requestId != null)
                request.Headers.Add("PayPal-Request-Id", requestId);

            if (body != null)
                request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");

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
