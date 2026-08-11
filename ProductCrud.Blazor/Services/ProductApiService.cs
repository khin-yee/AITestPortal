using System.Net.Http.Json;
using ProductCrud.Domain.DTOs;

namespace ProductCrud.Blazor.Services;

public class ProductApiService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<ProductApiService> _logger;

    public ProductApiService(HttpClient httpClient, ILogger<ProductApiService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<List<ProductDto>> GetProductsAsync()
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<List<ProductDto>>>("api/products");
            return response?.Data ?? [];
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching products.");
            return [];
        }
    }

    public async Task<ProductDto?> GetProductAsync(int id)
    {
        try
        {
            var response = await _httpClient.GetFromJsonAsync<ApiResponse<ProductDto>>($"api/products/{id}");
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error fetching product {Id}.", id);
            return null;
        }
    }

    public async Task<ProductDto?> CreateProductAsync(CreateProductDto product)
    {
        try
        {
            var httpResponse = await _httpClient.PostAsJsonAsync("api/products", product);
            if (!httpResponse.IsSuccessStatusCode) return null;
            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>();
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating product.");
            return null;
        }
    }

    public async Task<ProductDto?> UpdateProductAsync(int id, UpdateProductDto product)
    {
        try
        {
            var httpResponse = await _httpClient.PutAsJsonAsync($"api/products/{id}", product);
            if (!httpResponse.IsSuccessStatusCode) return null;
            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<ProductDto>>();
            return response?.Data;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating product {Id}.", id);
            return null;
        }
    }

    public async Task<bool> DeleteProductAsync(int id)
    {
        try
        {
            var httpResponse = await _httpClient.DeleteAsync($"api/products/{id}");
            return httpResponse.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting product {Id}.", id);
            return false;
        }
    }

    // ─── Internal response wrapper matching API ───────────────────────────────
    private sealed class ApiResponse<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Message { get; set; }
    }
}
