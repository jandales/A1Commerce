namespace A1Commerce.Core.DTO
{
    public class StoreProductReviews
    {
        public ReviewSummary Summary { get; set; } = new();

        public int[] Breakdown { get; set; } = new int[5];

        public List<StoreReview> Reviews { get; set; } = new();

        public StoreReview? Mine { get; set; }
    }

    public class StoreReview
    {
        public int Id { get; set; }
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;

        public string Author { get; set; } = string.Empty;

        public bool Verified { get; set; }

        public bool IsBlocked { get; set; }

        public DateTime? CreateAt { get; set; }
        public DateTime? ModifiedAt { get; set; }
    }
}
