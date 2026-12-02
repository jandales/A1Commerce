using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Route("api/Setting/company")]
    [Route("api/v{version:apiVersion}/Setting/company")]
    public class CompanySettingController : SettingControllerBase
    {
        private readonly ICompanySettingService _settings;

        public CompanySettingController(ICompanySettingService settings, ITranslator translator) : base(translator)
        {
            _settings = settings;
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromBody] CompanySettingsDto request)
        {
            await Validate(request);
            return Respond(await _settings.SaveAsync(request), "settings.saved");
        }
    }
}
