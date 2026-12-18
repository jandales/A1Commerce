namespace A1Commerce.Core.Entities
{
    public class Courier : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public int Position { get; set; }

        public string? TrackingLink { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
