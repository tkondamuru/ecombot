using PGW.AutoGlass.CSR.Infrastructure.RepositoryObjects;

namespace PGW.AutoGlass.CSR.Infrastructure.DataTransferObjects
{
    public class PartDetailsDto
    {
        public string PartNo { get; set; }
        public string PartDesc { get; set; }
        public int ItemUidNo { get; set; }
        public string? PartType { get; set; }
        public string? FavTypeCd { get; set; }
        public string? UserId { get; set; }
    }
}
