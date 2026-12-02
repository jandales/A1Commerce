using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Route("api/Setting/general")]
    [Route("api/v{version:apiVersion}/Setting/general")]
    public class GeneralSettingController : SettingControllerBase
    {
        private readonly IGeneralSettingService _settings;

        public GeneralSettingController(IGeneralSettingService settings, ITranslator translator) : base(translator)
        {
            _settings = settings;
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromBody] GeneralSettingsDto request)
        {
            await Validate(request);
            return Respond(await _settings.SaveAsync(request), "settings.saved");
        }
    }
}
