namespace CatalogDesk;

/// <summary>
/// Календарная цена, суммарный остаток и подготовка карточек каталога.
/// Модуль не обращается к окну, файлам и системным часам:
/// дата расчета и история заказов приходят параметрами.
/// </summary>
public static class Pricing
{
    // Правила задания собраны в одном месте.
    private const decimal FullPrice = 1m;
    private const decimal DiscountPrice = 0.75m; // скидка 25 %
    private const int ManyFrom = 6;              // «много» при остатке больше 5

    /// <summary>Границы предыдущего календарного месяца: Start входит в период, End не входит.</summary>
    public static (DateOnly Start, DateOnly End) PreviousMonth(DateOnly asOf)
    {
        if (asOf.Year == 1 && asOf.Month == 1)
            throw new ArgumentOutOfRangeException(nameof(asOf), "Нет предыдущего месяца для января первого года.");

        var currentMonth = new DateOnly(asOf.Year, asOf.Month, 1);
        return (currentMonth.AddMonths(-1), currentMonth);
    }

    /// <summary>Итоговая цена: базовая при заказе в предыдущем месяце, иначе со скидкой 25 %.</summary>
    public static PriceResult Calculate(decimal basePrice, string productId,
        IEnumerable<OrderLine> orders, DateOnly asOf)
    {
        if (basePrice < 0)
            throw new ArgumentOutOfRangeException(nameof(basePrice), "Цена не может быть отрицательной.");
        if (string.IsNullOrWhiteSpace(productId))
            throw new ArgumentException("Не указан код товара.", nameof(productId));
        ArgumentNullException.ThrowIfNull(orders);

        var (start, end) = PreviousMonth(asOf);
        bool hasOrders = orders.Any(o => o.ProductId == productId && o.Date >= start && o.Date < end);
        decimal factor = hasOrders ? FullPrice : DiscountPrice;
        // Половина копейки округляется от нуля: 7,515 -> 7,52.
        decimal price = Math.Round(basePrice * factor, 2, MidpointRounding.AwayFromZero);
        return new PriceResult(price, !hasOrders, start, end);
    }

    /// <summary>Сумма остатков по всем исполнениям модели и подпись «много» или «мало».</summary>
    public static (int Total, string Label) StockSummary(IEnumerable<StockItem> stocks)
    {
        ArgumentNullException.ThrowIfNull(stocks);
        var items = stocks.ToArray();
        if (items.Any(s => s.Quantity < 0))
            throw new ArgumentException("Остаток не может быть отрицательным.", nameof(stocks));

        int total = items.Sum(s => s.Quantity);
        return (total, total >= ManyFrom ? "много" : "мало");
    }

    /// <summary>Готовая карточка для окна: сведения о модели, цена, период, остаток и причина цены.</summary>
    public static ProductCard CreateCard(Product product, IEnumerable<OrderLine> orders, DateOnly asOf)
    {
        ArgumentNullException.ThrowIfNull(product);

        var result = Calculate(product.BasePrice, product.Id, orders, asOf);
        var stock = StockSummary(product.Stocks);
        // Верхняя граница в период не входит, поэтому показывается предыдущий день.
        var lastDay = result.PeriodEnd.AddDays(-1);
        return new ProductCard(product.Id, product.Name, product.Category, product.Manufacturer,
            product.Material, product.Description, product.BasePrice, result.Price, result.DiscountApplied,
            stock.Total, stock.Label,
            $"{result.PeriodStart:dd.MM.yyyy}–{lastDay:dd.MM.yyyy}",
            result.DiscountApplied
                ? "Заказов за прошлый месяц нет: скидка 25%."
                : "Есть заказ за прошлый месяц: базовая цена.");
    }
}
