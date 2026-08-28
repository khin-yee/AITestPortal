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
            var httpResponse = await _httpClient.GetAsync("http://localhost:5000/api/Products");
            if (httpResponse.StatusCode == System.Net.HttpStatusCode.Unauthorized)
            {
                _logger.LogWarning("API returned 401 Unauthorized when fetching products.");
                throw new UnauthorizedAccessException("Unable to load products. Please sign in again.");
            }

            if (!httpResponse.IsSuccessStatusCode)
            {
                _logger.LogWarning("API returned {StatusCode} when fetching products.", httpResponse.StatusCode);
                return [];
            }

            var response = await httpResponse.Content.ReadFromJsonAsync<ApiResponse<List<ProductDto>>>();
            return response?.Data ?? [];
        }
        catch (UnauthorizedAccessException)
        {
            throw;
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

    private sealed class ApiResponse<T>
    {
        public bool Success { get; set; }
        public T? Data { get; set; }
        public string? Message { get; set; }
    }
}
