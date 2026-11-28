namespace A1Commerce.Core.Entities
{
    /// <summary>
    /// A supplier that delivers stock. Lengths are in VendorMap, input rules in VendorValidator.
    /// A vendor with receipts cannot be deleted (FK Restrict); deactivate it instead.
    /// </summary>
    public class Vendor : BaseEntity
    {
        public string Name { get; set; } = string.Empty;

        public string? ContactPerson { get; set; }

        public string? Email { get; set; }

        public string? Phone { get; set; }

        public string? Address { get; set; }

        public string? Note { get; set; }

        /// <summary>Inactive vendors cannot be picked on new receipts.</summary>
        public bool IsActive { get; set; } = true;
    }
}
