using A1Commerce.Core.Auth;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [ApiController]
    [Authorize(Roles = Roles.Admin)]
    public abstract class SettingControllerBase : ControllerBase
    {
        private readonly ITranslator _translator;

        protected SettingControllerBase(ITranslator translator)
        {
            _translator = translator;
        }

        protected IActionResult Respond<T>(T data, string key = "messages.retrieved") => Ok(ApiResponse<T>.SuccessResult(data, _translator.Get(key)));

        protected async Task Validate<T>(T model)
        {
            var validator = HttpContext.RequestServices.GetService<IValidator<T>>();

            if (validator != null)
                await validator.ValidateAndThrowAsync(model);
        }
    }
}
