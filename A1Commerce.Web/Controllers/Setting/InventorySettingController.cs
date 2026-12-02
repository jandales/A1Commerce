using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Route("api/Setting/inventory")]
    [Route("api/v{version:apiVersion}/Setting/inventory")]
    public class InventorySettingController : SettingControllerBase
    {
        private readonly IInventorySettingService _settings;

        public InventorySettingController(IInventorySettingService settings, ITranslator translator) : base(translator)
        {
            _settings = settings;
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromBody] InventorySettingsDto request)
        {
            await Validate(request);
            return Respond(await _settings.SaveAsync(request), "settings.saved");
        }
    }
}
