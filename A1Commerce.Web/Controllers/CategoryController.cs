using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Auth;
using A1Commerce.Core.Entities;
using A1Commerce.Core.Exceptions;
using A1Commerce.Web.FileStorage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    /// <summary>Product categories. Administrators only.</summary>
    [Authorize(Roles = Roles.Admin)]
    public class CategoryController : BaseController<Category>
    {
        private static readonly string[] ImageExtensions = { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        private readonly ICategoryBusinessLayer _categories;
        private readonly IFileUploader _uploader;

        public CategoryController(ICategoryBusinessLayer service, IFileUploader uploader) : base(service)
        {
            _categories = service;
            _uploader = uploader;
        }

        /// <summary>Uploads the category image and saves it as the category's Image.</summary>
        [HttpPost("{id}/image")]
        public async Task<IActionResult> UploadImage(int id, IFormFile file)
        {
            var category = await _categories.GetByIdAsync(id) ?? throw NotFoundException.ForEntity(nameof(Category));

            var extension = Path.GetExtension(file?.FileName ?? string.Empty).ToLowerInvariant();
            if (!ImageExtensions.Contains(extension))
                throw new ArgumentException($"Only images can be uploaded here ({string.Join(", ", ImageExtensions)}).");

            var stored = await _uploader.StoreAsync(file!, $"categories/{id}", cancellationToken: HttpContext.RequestAborted);
            category.Image = stored.Url ?? stored.Path;
            await _categories.UpdateSync(category);

            return OkResponse(category, Translate("messages.updated"));
        }
    }
}
