using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace QuanLyKyTucXa.Infrastructure.ExternalServices;

public sealed record VietQrOptions(string BankId, string AccountNo, string AccountName);

public sealed record VietQrImageResult(bool Success, string Url, byte[]? ImageBytes, string? ErrorMessage);

public sealed class VietQrService
{
    private const string GenerateApiUrl = "https://api.vietqr.io/v2/generate";

    private static readonly Dictionary<string, int> BankBinMap = new(StringComparer.OrdinalIgnoreCase)
    {
        ["MB"] = 970422,
        ["MBBANK"] = 970422,
        ["VCB"] = 970436,
        ["VIETCOMBANK"] = 970436,
        ["TCB"] = 970407,
        ["TECHCOMBANK"] = 970407,
        ["BIDV"] = 970418,
        ["ICB"] = 970415,
        ["VIETINBANK"] = 970415,
        ["ACB"] = 970416,
        ["VPB"] = 970432,
        ["VPBANK"] = 970432,
        ["TPB"] = 970423,
        ["TPBANK"] = 970423,
        ["AGRIBANK"] = 970405,
        ["VBA"] = 970405,
        ["STB"] = 970403,
        ["SACOMBANK"] = 970403,
        ["HDB"] = 970437,
        ["HDBANK"] = 970437,
        ["VIB"] = 970441,
        ["SHB"] = 970443,
        ["MSB"] = 970426,
        ["OCB"] = 970448
    };

    private static readonly HttpClient Http = CreateHttpClient();

    private static HttpClient CreateHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) KtxHome/1.0");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json,image/png,image/*;q=0.8,*/*;q=0.5");
        return client;
    }

    private static readonly VietQrOptions FallbackOptions = new("MB", "0123456789", "KTX HOME");

    public VietQrOptions DefaultOptions { get; }

    public VietQrService() : this(LoadDefaultOptions()) { }

    public VietQrService(VietQrOptions defaultOptions)
    {
        DefaultOptions = NormalizeOptions(defaultOptions);
    }

    public static VietQrOptions LoadDefaultOptions()
    {
        var bankId = FallbackOptions.BankId;
        var accountNo = FallbackOptions.AccountNo;
        var accountName = FallbackOptions.AccountName;

        foreach (var fileName in new[] { "appsettings.json", "appsettings.local.json" })
        {
            var path = Path.Combine(AppContext.BaseDirectory, fileName);
            if (!File.Exists(path)) continue;

            try
            {
                using var doc = JsonDocument.Parse(
                    File.ReadAllText(path),
                    new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

                if (!doc.RootElement.TryGetProperty("VietQr", out var section) || section.ValueKind != JsonValueKind.Object)
                    continue;

                if (section.TryGetProperty("BankId", out var b) && !string.IsNullOrWhiteSpace(b.GetString()))
                    bankId = b.GetString()!.Trim();
                if (section.TryGetProperty("AccountNo", out var a) && !string.IsNullOrWhiteSpace(a.GetString()))
                    accountNo = a.GetString()!.Trim();
                if (section.TryGetProperty("AccountName", out var n) && !string.IsNullOrWhiteSpace(n.GetString()))
                    accountName = n.GetString()!.Trim();
            }
            catch
            {
                // Bỏ qua lỗi đọc file cấu hình cục bộ và giữ giá trị mặc định.
            }
        }

        bankId = EnvOrDefault("VietQr__BankId", bankId);
        accountNo = EnvOrDefault("VietQr__AccountNo", accountNo);
        accountName = EnvOrDefault("VietQr__AccountName", accountName);

        return new VietQrOptions(bankId, accountNo, accountName);
    }

    public string BuildQrUrl(string? bankId, string? accountNo, decimal amount, string? addInfo, string? accountName = null)
    {
        var bank = string.IsNullOrWhiteSpace(bankId) ? DefaultOptions.BankId : bankId.Trim();
        var account = string.IsNullOrWhiteSpace(accountNo) ? DefaultOptions.AccountNo : accountNo.Trim();
        var name = string.IsNullOrWhiteSpace(accountName) ? DefaultOptions.AccountName : accountName.Trim();
        var roundedAmount = Math.Max(1m, Math.Round(amount, 0, MidpointRounding.AwayFromZero));
        var info = (addInfo ?? "").Trim();
        if (info.Length > 50) info = info[..50];

        return $"https://img.vietqr.io/image/{Uri.EscapeDataString(bank)}-{Uri.EscapeDataString(account)}-compact2.png"
             + $"?amount={roundedAmount.ToString("0", CultureInfo.InvariantCulture)}"
             + $"&addInfo={Uri.EscapeDataString(info)}"
             + $"&accountName={Uri.EscapeDataString(name)}";
    }

    public async Task<VietQrImageResult> LoadQrImageAsync(
        string? bankId,
        string? accountNo,
        decimal amount,
        string? addInfo,
        string? accountName = null,
        CancellationToken cancellationToken = default)
    {
        if (amount <= 0)
            return new VietQrImageResult(false, "", null, "Số tiền tạo mã QR phải lớn hơn 0.");

        var bank = string.IsNullOrWhiteSpace(bankId) ? DefaultOptions.BankId : bankId.Trim();
        var account = string.IsNullOrWhiteSpace(accountNo) ? DefaultOptions.AccountNo : accountNo.Trim();
        var name = string.IsNullOrWhiteSpace(accountName) ? DefaultOptions.AccountName : accountName.Trim();
        if (bank.Length == 0 || account.Length == 0)
            return new VietQrImageResult(false, "", null, "Thiếu mã ngân hàng hoặc số tài khoản nhận tiền.");

        var url = BuildQrUrl(bank, account, amount, addInfo, name);
        var roundedAmount = (long)Math.Max(1m, Math.Round(amount, 0, MidpointRounding.AwayFromZero));
        var info = (addInfo ?? "").Trim();
        if (info.Length > 50) info = info[..50];

        try
        {
            if (TryResolveBankBin(bank, out var acqId))
            {
                var apiResult = await TryGeneratePngFromApiAsync(acqId, account, name, roundedAmount, info, url, cancellationToken);
                if (apiResult.Success)
                    return apiResult;
                if (apiResult.ErrorMessage is not null && apiResult.ErrorMessage.StartsWith("VietQR:", StringComparison.Ordinal))
                    return apiResult;
            }

            using var response = await Http.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return new VietQrImageResult(false, url, null,
                    $"Không tải được mã VietQR (mã {(int)response.StatusCode}). Vẫn có thể thu tiền mặt.");
            }

            var mediaType = response.Content.Headers.ContentType?.MediaType ?? "";
            if (!IsRasterImageMediaType(mediaType))
            {
                return new VietQrImageResult(false, url, null,
                    "VietQR trả về định dạng SVG không hỗ trợ hiển thị trực tiếp. Hãy kiểm tra mã ngân hàng (VD: MB, VCB, TCB, BIDV).");
            }

            var bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0)
                return new VietQrImageResult(false, url, null, "Máy chủ VietQR trả về dữ liệu ảnh rỗng.");

            return new VietQrImageResult(true, url, bytes, null);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return new VietQrImageResult(false, url, null, "Đã hủy tải mã VietQR.");
        }
        catch (OperationCanceledException)
        {
            return new VietQrImageResult(false, url, null, "Tải mã VietQR quá thời gian chờ. Vẫn có thể thu tiền mặt bình thường.");
        }
        catch (HttpRequestException)
        {
            return new VietQrImageResult(false, url, null, "Không có kết nối mạng tới VietQR. Vẫn có thể thu tiền mặt hoặc chuyển khoản thường.");
        }
        catch (Exception)
        {
            return new VietQrImageResult(false, url, null, "Không thể tải mã VietQR lúc này.");
        }
    }

    private static async Task<VietQrImageResult> TryGeneratePngFromApiAsync(
        int acqId,
        string accountNo,
        string accountName,
        long amount,
        string addInfo,
        string fallbackUrl,
        CancellationToken cancellationToken)
    {
        var payload = JsonSerializer.Serialize(new
        {
            accountNo,
            accountName,
            acqId,
            amount,
            addInfo,
            template = "compact2"
        });

        using var content = new StringContent(payload, Encoding.UTF8, "application/json");
        using var response = await Http.PostAsync(GenerateApiUrl, content, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return new VietQrImageResult(false, fallbackUrl, null, null);

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var code = root.TryGetProperty("code", out var codeEl) ? codeEl.GetString() : null;
        if (!string.Equals(code, "00", StringComparison.Ordinal))
        {
            var desc = root.TryGetProperty("desc", out var descEl) ? descEl.GetString() : null;
            return new VietQrImageResult(false, fallbackUrl, null,
                string.IsNullOrWhiteSpace(desc) ? "VietQR: Thông tin tài khoản hoặc ngân hàng chưa hợp lệ." : $"VietQR: {desc}");
        }

        if (!root.TryGetProperty("data", out var dataEl) ||
            !dataEl.TryGetProperty("qrDataURL", out var dataUrlEl))
            return new VietQrImageResult(false, fallbackUrl, null, null);

        var dataUrl = dataUrlEl.GetString();
        if (string.IsNullOrWhiteSpace(dataUrl))
            return new VietQrImageResult(false, fallbackUrl, null, null);

        var commaIndex = dataUrl.IndexOf(',');
        if (commaIndex < 0)
            return new VietQrImageResult(false, fallbackUrl, null, null);

        var base64 = dataUrl[(commaIndex + 1)..];
        var bytes = Convert.FromBase64String(base64);
        if (bytes.Length == 0)
            return new VietQrImageResult(false, fallbackUrl, null, null);

        return new VietQrImageResult(true, GenerateApiUrl, bytes, null);
    }

    private static bool TryResolveBankBin(string bankId, out int bin)
    {
        if (BankBinMap.TryGetValue(bankId, out bin))
            return true;
        return int.TryParse(bankId, NumberStyles.Integer, CultureInfo.InvariantCulture, out bin) && bin > 100000;
    }

    private static bool IsRasterImageMediaType(string mediaType) =>
        mediaType.Equals("image/png", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("image/jpeg", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("image/jpg", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("image/bmp", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("image/gif", StringComparison.OrdinalIgnoreCase)
        || mediaType.Equals("image/webp", StringComparison.OrdinalIgnoreCase);

    private static VietQrOptions NormalizeOptions(VietQrOptions options) => new(
        string.IsNullOrWhiteSpace(options.BankId) ? FallbackOptions.BankId : options.BankId.Trim(),
        string.IsNullOrWhiteSpace(options.AccountNo) ? FallbackOptions.AccountNo : options.AccountNo.Trim(),
        string.IsNullOrWhiteSpace(options.AccountName) ? FallbackOptions.AccountName : options.AccountName.Trim());

    private static string EnvOrDefault(string key, string current)
    {
        var value = Environment.GetEnvironmentVariable(key);
        return string.IsNullOrWhiteSpace(value) ? current : value.Trim();
    }
}
