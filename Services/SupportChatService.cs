using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RazorDemo.Data;
using RazorDemo.Models;

namespace RazorDemo.Services;

public sealed class SupportChatService
{
    private static readonly string[] GreetingKeywords = ["xin chao", "chao", "hello", "hi", "hey"];
    private static readonly string[] ProductKeywords = ["san pham", "dien thoai", "phone", "laptop", "goi y", "tu van", "mua gi", "tim"];
    private static readonly string[] PriceKeywords = ["gia", "bao nhieu", "re nhat", "dat nhat", "tam gia"];
    private static readonly string[] StockKeywords = ["con hang", "ton kho", "stock", "san co", "het hang"];
    private static readonly string[] AuthKeywords = ["dang ky", "tao tai khoan", "mo tai khoan", "dang nhap", "tai khoan", "mat khau"];
    private static readonly string[] CartKeywords = ["gio hang", "dat hang", "mua hang", "thanh toan", "checkout"];
    private static readonly string[] ContactKeywords = ["lien he", "nhan vien", "tu van vien", "ho tro", "gop y", "khieu nai", "y kien"];
    private static readonly string[] StopWords = ["toi", "muon", "can", "hoi", "ve", "cho", "xin", "shop", "ad", "admin", "sp", "san", "pham", "co", "khong", "la", "nay", "kia", "giup"];
    private static readonly IReadOnlyList<string> DefaultSuggestions = ["Gợi ý điện thoại", "Giá rẻ nhất", "Cách đăng ký"];

    private readonly ApplicationDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AiChatOptions _aiChatOptions;
    private readonly ILogger<SupportChatService> _logger;

    public SupportChatService(
        ApplicationDbContext context,
        IHttpClientFactory httpClientFactory,
        IOptions<AiChatOptions> aiChatOptions,
        ILogger<SupportChatService> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _aiChatOptions = aiChatOptions.Value;
        _logger = logger;
    }

    public async Task<SupportChatReply> GetReplyAsync(string? rawMessage, bool isAuthenticated, string? username)
    {
        var message = Normalize(rawMessage);
        if (string.IsNullOrWhiteSpace(message))
        {
            return CreateReply(
                "Bạn cứ nhập câu hỏi ngắn gọn như: tìm điện thoại, giá rẻ nhất, sản phẩm còn hàng hay cách đăng ký tài khoản.",
                suggestions: DefaultSuggestions);
        }

        var localGuideReply = await TryGetLocalReplyAsync(message, isAuthenticated, username);
        var aiReply = await TryGetAiReplyAsync(rawMessage!, message, isAuthenticated, username, localGuideReply);
        if (aiReply is not null)
        {
            return aiReply;
        }

        if (localGuideReply is not null)
        {
            return localGuideReply;
        }

        return CreateReply(
            "Mình chưa tự tin trả lời chính xác câu đó. Bạn có thể hỏi theo các dạng như tìm sản phẩm, giá, tồn kho, tài khoản hoặc chuyển sang trang liên hệ để nhân viên tư vấn tiếp.",
            "/ContactPage",
            "Chuyển sang liên hệ",
            ["Gợi ý điện thoại", "Giá rẻ nhất", "Liên hệ tư vấn"]);
    }

    private async Task<SupportChatReply?> TryGetAiReplyAsync(string rawMessage, string normalizedMessage, bool isAuthenticated, string? username, SupportChatReply? localGuideReply)
    {
        if (!_aiChatOptions.Enabled || !string.Equals(_aiChatOptions.Provider, "Gemini", StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(_aiChatOptions.ApiKey))
        {
            return null;
        }

        try
        {
            var productContext = await BuildProductContextAsync();
            var prompt = BuildPrompt(rawMessage, normalizedMessage, isAuthenticated, username, productContext);
            var aiText = await GenerateGeminiReplyAsync(prompt);
            if (string.IsNullOrWhiteSpace(aiText))
            {
                return null;
            }

            return MergeAiAndGuideReply(aiText, localGuideReply);
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Gemini chatbot request failed. Falling back to local support rules.");
            return null;
        }
    }

    private async Task<SupportChatReply?> TryGetLocalReplyAsync(string message, bool isAuthenticated, string? username)
    {
        if (ContainsAny(message, GreetingKeywords))
        {
            var greeting = isAuthenticated && !string.IsNullOrWhiteSpace(username)
                ? $"Chào {username}, mình có thể hỗ trợ về sản phẩm, tài khoản, giỏ hàng và liên hệ tư vấn."
                : "Chào bạn, mình có thể hỗ trợ về sản phẩm, tài khoản, giỏ hàng và liên hệ tư vấn.";

            return CreateReply(greeting, suggestions: ["Tìm laptop", "Giá sản phẩm", "Liên hệ tư vấn"]);
        }

        var productReply = await TryBuildProductReplyAsync(message);
        if (productReply is not null)
        {
            return productReply;
        }

        var priceReply = await TryBuildPriceReplyAsync(message);
        if (priceReply is not null)
        {
            return priceReply;
        }

        if (ContainsAny(message, AuthKeywords))
        {
            if (message.Contains("dang ky") || message.Contains("tao tai khoan") || message.Contains("mo tai khoan"))
            {
                return CreateReply(
                    "Bạn có thể tự tạo tài khoản ngay trên trang đăng ký. Sau khi gửi thông tin hợp lệ, hệ thống sẽ tạo tài khoản customer cho bạn.",
                    "/Register",
                    "Mở trang đăng ký",
                    ["Đăng nhập thế nào?", "Hiển thị mật khẩu ở đâu?"]);
            }

            return CreateReply(
                "Bạn có thể đăng nhập bằng tài khoản đã tạo ở trang đăng nhập. Nếu đang cần mở tài khoản mới thì dùng trang đăng ký.",
                "/Login",
                "Mở trang đăng nhập",
                ["Mở trang đăng ký", "Giỏ hàng hoạt động ra sao?"]);
        }

        if (ContainsAny(message, CartKeywords))
        {
            return CreateReply(
                "Sau khi đăng nhập, bạn có thể thêm sản phẩm vào giỏ hàng và mở trang giỏ hàng để xem lại trước khi đặt hàng.",
                "/Cart",
                "Mở giỏ hàng",
                ["Tìm điện thoại", "Giá rẻ nhất", "Liên hệ tư vấn"]);
        }

        if (ContainsAny(message, ContactKeywords))
        {
            return CreateReply(
                "Nếu bạn cần trao đổi sâu hơn với nhân viên, hãy để lại thông tin ở trang liên hệ. Nhân viên có thể dựa trên nội dung đó để phản hồi tiếp.",
                "/ContactPage",
                "Mở trang liên hệ",
                ["Tìm laptop", "Sản phẩm còn hàng", "Cách đăng ký"]);
        }

        return null;
    }

    private async Task<string> BuildProductContextAsync()
    {
        var products = await _context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .OrderBy(product => product.Id)
            .Select(product => new
            {
                product.Id,
                product.Name,
                product.Description,
                product.Price,
                product.Stock,
                CategoryName = product.Category != null ? product.Category.Name : string.Empty
            })
            .ToListAsync();

        if (products.Count == 0)
        {
            return "Hiện chưa có dữ liệu sản phẩm trong hệ thống.";
        }

        var lines = products.Select(product =>
            $"- ID {product.Id}: {product.Name} | danh mục: {(string.IsNullOrWhiteSpace(product.CategoryName) ? "Khác" : product.CategoryName)} | giá: {FormatCurrency(product.Price)} | tồn kho: {product.Stock} | mô tả: {product.Description}");

        return string.Join("\n", lines);
    }

    private string BuildPrompt(string rawMessage, string normalizedMessage, bool isAuthenticated, string? username, string productContext)
    {
        var authStatus = isAuthenticated
            ? $"Người dùng hiện đã đăng nhập với tên '{username}'."
            : "Người dùng hiện chưa đăng nhập.";

        return $"""
Bạn là chatbot chăm sóc khách hàng cho web app RazorDemo, trả lời bằng tiếng Việt tự nhiên, ngắn gọn, rõ ràng và hữu ích.

Nguyên tắc:
- Chỉ trả lời trong phạm vi hỗ trợ mua sắm, tài khoản, giỏ hàng, liên hệ tư vấn và thông tin sản phẩm của RazorDemo.
- Nếu người dùng hỏi ngoài phạm vi web app, hãy nói rõ bạn chỉ hỗ trợ các vấn đề liên quan RazorDemo và hướng họ quay lại câu hỏi phù hợp.
- Không bịa dữ liệu. Nếu thông tin không có trong context, hãy nói là chưa có dữ liệu chắc chắn và đề xuất để lại liên hệ.
- Nếu câu hỏi liên quan tài khoản: giải thích có thể tự đăng ký customer tại trang đăng ký và đăng nhập ở trang đăng nhập.
- Nếu câu hỏi liên quan tư vấn sâu, khiếu nại, hợp tác, hoặc thông tin không chắc chắn: mời người dùng để lại thông tin ở trang Liên hệ.
- Nếu câu hỏi về sản phẩm, ưu tiên dùng đúng dữ liệu trong context bên dưới.

Thông tin ứng dụng:
- Trang đăng ký: /Register
- Trang đăng nhập: /Login
- Trang liên hệ: /ContactPage
- Giỏ hàng: /Cart/Index

Trạng thái người dùng:
{authStatus}

Dữ liệu sản phẩm hiện có:
{productContext}

Câu hỏi gốc của người dùng:
{rawMessage}

Phiên bản chuẩn hóa không dấu để tham chiếu tìm ý:
{normalizedMessage}

Hãy trả lời trực tiếp cho người dùng. Không nhắc tới từ 'context', 'prompt', 'hệ thống' hay 'chuẩn hóa'.
""";
    }

    private async Task<string?> GenerateGeminiReplyAsync(string prompt)
    {
        var baseUrl = _aiChatOptions.BaseUrl.TrimEnd('/');
        var requestUrl = $"{baseUrl}/v1beta/models/{_aiChatOptions.Model}:generateContent?key={Uri.EscapeDataString(_aiChatOptions.ApiKey)}";
        var payload = new GeminiRequest
        {
            Contents =
            [
                new GeminiContent
                {
                    Parts =
                    [
                        new GeminiPart
                        {
                            Text = prompt
                        }
                    ]
                }
            ],
            GenerationConfig = new GeminiGenerationConfig
            {
                Temperature = 0.4m,
                MaxOutputTokens = 500
            }
        };

        var client = _httpClientFactory.CreateClient();
        using var response = await client.PostAsJsonAsync(requestUrl, payload);
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync();
            _logger.LogWarning("Gemini returned status code {StatusCode}. Body: {Body}", (int)response.StatusCode, errorBody);
            return null;
        }

        using var stream = await response.Content.ReadAsStreamAsync();
        using var document = await JsonDocument.ParseAsync(stream);
        if (!document.RootElement.TryGetProperty("candidates", out var candidates) || candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var content) || !content.TryGetProperty("parts", out var parts) || parts.GetArrayLength() == 0)
        {
            return null;
        }

        var builder = new StringBuilder();
        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("text", out var textElement))
            {
                builder.AppendLine(textElement.GetString());
            }
        }

        var result = builder.ToString().Trim();
        return string.IsNullOrWhiteSpace(result) ? null : result;
    }

    private static SupportChatReply MergeAiAndGuideReply(string aiMessage, SupportChatReply? localGuideReply)
    {
        return new SupportChatReply
        {
            Message = aiMessage,
            FollowUpUrl = localGuideReply?.FollowUpUrl,
            FollowUpLabel = localGuideReply?.FollowUpLabel,
            Suggestions = localGuideReply?.Suggestions.Count > 0 ? localGuideReply.Suggestions : DefaultSuggestions
        };
    }

    private async Task<SupportChatReply?> TryBuildProductReplyAsync(string message)
    {
        if (!ContainsAny(message, ProductKeywords) && !ContainsAny(message, StockKeywords))
        {
            return null;
        }

        var products = await _context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .ToListAsync();

        var matches = products
            .Select(product => new ProductMatch(product, GetMatchScore(message, product)))
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Product.Price)
            .Take(3)
            .ToList();

        if (matches.Count == 0)
        {
            return null;
        }

        if (ContainsAny(message, StockKeywords))
        {
            var top = matches[0].Product;
            var stockText = top.Stock > 0
                ? $"{top.Name} hiện còn {top.Stock} sản phẩm trong kho."
                : $"{top.Name} hiện đang tạm hết hàng.";

            return CreateReply(stockText, "/Product/Details/" + top.Id, "Xem chi tiết sản phẩm", ["Giá sản phẩm này", "Gợi ý sản phẩm khác"]);
        }

        var lines = matches.Select(match =>
        {
            var categoryName = string.IsNullOrWhiteSpace(match.Product.Category?.Name) ? "Khác" : match.Product.Category!.Name;
            return $"- {match.Product.Name} | {FormatCurrency(match.Product.Price)} | {categoryName} | tồn kho: {match.Product.Stock}";
        });

        var response = "Mình tìm được vài sản phẩm phù hợp:\n" + string.Join("\n", lines);
        return CreateReply(response, "/", "Xem trang sản phẩm", ["Sản phẩm còn hàng", "Giá rẻ nhất", "Liên hệ tư vấn"]);
    }

    private async Task<SupportChatReply?> TryBuildPriceReplyAsync(string message)
    {
        if (!ContainsAny(message, PriceKeywords))
        {
            return null;
        }

        var products = await _context.Products
            .AsNoTracking()
            .Include(product => product.Category)
            .ToListAsync();

        if (products.Count == 0)
        {
            return CreateReply("Hiện chưa có dữ liệu sản phẩm để báo giá.");
        }

        var directMatches = products
            .Select(product => new ProductMatch(product, GetMatchScore(message, product)))
            .Where(match => match.Score > 0)
            .OrderByDescending(match => match.Score)
            .ThenBy(match => match.Product.Price)
            .Take(3)
            .ToList();

        if (directMatches.Count > 0)
        {
            var lines = directMatches.Select(match => $"- {match.Product.Name}: {FormatCurrency(match.Product.Price)}");
            return CreateReply(
                "Giá của các sản phẩm phù hợp là:\n" + string.Join("\n", lines),
                "/",
                "Xem thêm sản phẩm",
                ["Sản phẩm còn hàng", "Tìm laptop", "Liên hệ tư vấn"]);
        }

        var cheapest = products.OrderBy(product => product.Price).First();
        var priciest = products.OrderByDescending(product => product.Price).First();

        return CreateReply(
            $"Khoảng giá hiện tại từ {FormatCurrency(cheapest.Price)} đến {FormatCurrency(priciest.Price)}. Rẻ nhất là {cheapest.Name}, cao nhất là {priciest.Name}.",
            "/",
            "Xem danh sách sản phẩm",
            ["Gợi ý điện thoại", "Gợi ý laptop", "Liên hệ tư vấn"]);
    }

    private static SupportChatReply CreateReply(string message, string? followUpUrl = null, string? followUpLabel = null, IReadOnlyList<string>? suggestions = null)
    {
        return new SupportChatReply
        {
            Message = message,
            FollowUpUrl = followUpUrl,
            FollowUpLabel = followUpLabel,
            Suggestions = suggestions ?? Array.Empty<string>()
        };
    }

    private static int GetMatchScore(string message, Product product)
    {
        var score = 0;
        var productName = Normalize(product.Name);
        var productDescription = Normalize(product.Description);
        var categoryName = Normalize(product.Category?.Name);
        var aliases = BuildAliases(product, categoryName);

        if (message.Contains(productName, StringComparison.Ordinal))
        {
            score += 8;
        }

        foreach (var alias in aliases)
        {
            if (!string.IsNullOrWhiteSpace(alias) && message.Contains(alias, StringComparison.Ordinal))
            {
                score += 3;
            }
        }

        foreach (var token in productName.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (token.Length >= 3 && !StopWords.Contains(token) && message.Contains(token, StringComparison.Ordinal))
            {
                score += 1;
            }
        }

        if (!string.IsNullOrWhiteSpace(categoryName) && message.Contains(categoryName, StringComparison.Ordinal))
        {
            score += 2;
        }

        if (categoryName == "phone" && (message.Contains("dien thoai", StringComparison.Ordinal) || message.Contains("iphone", StringComparison.Ordinal) || message.Contains("samsung", StringComparison.Ordinal)))
        {
            score += 2;
        }

        if (categoryName == "laptop" && message.Contains("laptop", StringComparison.Ordinal))
        {
            score += 2;
        }

        if (productDescription.Length > 0 && message.Contains(productDescription, StringComparison.Ordinal))
        {
            score += 2;
        }

        return score;
    }

    private static IEnumerable<string> BuildAliases(Product product, string categoryName)
    {
        if (product.Name.Contains("iphone", StringComparison.OrdinalIgnoreCase))
        {
            yield return "iphone";
        }

        if (product.Name.Contains("samsung", StringComparison.OrdinalIgnoreCase))
        {
            yield return "samsung";
            yield return "galaxy";
        }

        if (product.Name.Contains("dell", StringComparison.OrdinalIgnoreCase))
        {
            yield return "dell";
            yield return "xps";
        }

        if (categoryName == "phone")
        {
            yield return "dien thoai";
        }

        if (categoryName == "laptop")
        {
            yield return "laptop";
        }
    }

    private static bool ContainsAny(string message, IEnumerable<string> keywords)
    {
        return keywords.Any(keyword => message.Contains(keyword, StringComparison.Ordinal));
    }

    private static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (character == 'đ')
            {
                builder.Append('d');
                continue;
            }

            var category = CharUnicodeInfo.GetUnicodeCategory(character);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                builder.Append(character);
            }
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    private static string FormatCurrency(decimal price)
    {
        return string.Format(CultureInfo.GetCultureInfo("vi-VN"), "{0:N0} đ", price);
    }

    private sealed record ProductMatch(Product Product, int Score);
}

public sealed class SupportChatReply
{
    public string Message { get; init; } = string.Empty;

    public string? FollowUpUrl { get; init; }

    public string? FollowUpLabel { get; init; }

    public IReadOnlyList<string> Suggestions { get; init; } = Array.Empty<string>();
}

internal sealed class GeminiRequest
{
    public List<GeminiContent> Contents { get; set; } = new();

    public GeminiGenerationConfig GenerationConfig { get; set; } = new();
}

internal sealed class GeminiContent
{
    public List<GeminiPart> Parts { get; set; } = new();
}

internal sealed class GeminiPart
{
    public string Text { get; set; } = string.Empty;
}

internal sealed class GeminiGenerationConfig
{
    public decimal Temperature { get; set; }

    public int MaxOutputTokens { get; set; }
}