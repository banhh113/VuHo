using CLBVo.ViewModels;
using System.Text.Json;

namespace CLBVo.Services;

public class CartService
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private const string CartSessionKey = "Cart";

    public CartService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ISession Session => _httpContextAccessor.HttpContext!.Session;

    public List<CartItem> GetCart()
    {
        var json = Session.GetString(CartSessionKey);
        if (string.IsNullOrEmpty(json)) return new List<CartItem>();
        return JsonSerializer.Deserialize<List<CartItem>>(json) ?? new List<CartItem>();
    }

    public void SaveCart(List<CartItem> cart)
    {
        Session.SetString(CartSessionKey, JsonSerializer.Serialize(cart));
    }

    public void ClearCart()
    {
        Session.Remove(CartSessionKey);
    }
}