using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Route("api/[controller]")]
    [Route("api/v{version:apiVersion}/[controller]")]
    public class SettingController : SettingControllerBase
    {
        private readonly IStoreSettingService _settings;

        public SettingController(IStoreSettingService settings, ITranslator translator) : base(translator)
        {
            _settings = settings;
        }

        [HttpGet]
        public async Task<IActionResult> Get() => Respond(await _settings.GetAsync());

        [HttpGet("options")]
        public async Task<IActionResult> Options() => Respond(await _settings.OptionsAsync());

        [AllowAnonymous]
        [HttpGet("public")]
        public async Task<IActionResult> Public() => Respond(await _settings.PublicAsync());
    }
}
