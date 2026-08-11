using System.Text.Json.Serialization;

namespace TradingPlatform.Api.Models;

/// <summary>Request/response shapes for the GTN (Global Trading Network) sandbox API used
/// by Al Jazira Capital. Field names mirror the Postman collection exactly (camelCase).</summary>

public record GtnCreateOrderRequest(
    [property: JsonPropertyName("accountNumber")] string AccountNumber,
    [property: JsonPropertyName("symbol")] string Symbol,
    [property: JsonPropertyName("exchange")] string Exchange,
    [property: JsonPropertyName("quantity")] decimal Quantity,
    [property: JsonPropertyName("orderType")] string OrderType,
    [property: JsonPropertyName("orderSide")] int OrderSide,
    [property: JsonPropertyName("price")] decimal? Price = null,
    [property: JsonPropertyName("tif")] int Tif = 0,
    [property: JsonPropertyName("tradingSession")] string TradingSession = "REG",
    [property: JsonPropertyName("securityType")] string SecurityType = "CS",
    [property: JsonPropertyName("orderValue")] int? OrderValue = null,
    [property: JsonPropertyName("externalOrderId")] string? ExternalOrderId = null);

public record GtnAmendOrderRequest(
    [property: JsonPropertyName("orderId")] string OrderId,
    [property: JsonPropertyName("orderReferenceId")] string? OrderReferenceId = null,
    [property: JsonPropertyName("amount")] decimal? Amount = null,
    [property: JsonPropertyName("price")] decimal? Price = null,
    [property: JsonPropertyName("tif")] int? Tif = null,
    [property: JsonPropertyName("quantity")] decimal? Quantity = null,
    [property: JsonPropertyName("orderType")] string? OrderType = null);

public record GtnCancelOrderRequest(
    [property: JsonPropertyName("orderId")] string OrderId,
    [property: JsonPropertyName("orderReferenceId")] string? OrderReferenceId = null);

public record GtnOrderChargesRequest(
    [property: JsonPropertyName("accountNumber")] string AccountNumber,
    [property: JsonPropertyName("quantity")] decimal Quantity,
    [property: JsonPropertyName("price")] decimal Price,
    [property: JsonPropertyName("exchange")] string Exchange,
    [property: JsonPropertyName("symbol")] string Symbol,
    [property: JsonPropertyName("tradingSession")] string TradingSession,
    [property: JsonPropertyName("securityType")] string SecurityType,
    [property: JsonPropertyName("orderSide")] int OrderSide);
