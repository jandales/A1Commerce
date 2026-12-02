using A1Commerce.BusinessLayer.Implementation;
using A1Commerce.Core.DTO;
using A1Commerce.Core.Localization;
using Microsoft.AspNetCore.Mvc;

namespace A1Commerce.Web.Controllers
{
    [Route("api/Setting/payments")]
    [Route("api/v{version:apiVersion}/Setting/payments")]
    public class PaymentSettingController : SettingControllerBase
    {
        private readonly IPaymentSettingService _settings;

        public PaymentSettingController(IPaymentSettingService settings, ITranslator translator) : base(translator)
        {
            _settings = settings;
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromBody] PaymentSettingsDto request)
        {
            await Validate(request);
            return Respond(await _settings.SaveAsync(request), "settings.saved");
        }
    }
}
