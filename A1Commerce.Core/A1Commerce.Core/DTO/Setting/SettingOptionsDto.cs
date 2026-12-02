namespace A1Commerce.Core.DTO
{
    public class SettingOptionsDto
    {
        public List<SettingOptionDto> DateFormats { get; set; } = new();
        public List<SettingOptionDto> TimeFormats { get; set; } = new();
        public List<TimeZoneOptionDto> TimeZones { get; set; } = new();
        public List<CurrencyOptionDto> Currencies { get; set; } = new();
    }
}
