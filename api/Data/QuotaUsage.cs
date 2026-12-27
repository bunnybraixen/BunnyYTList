using System.ComponentModel.DataAnnotations;

namespace BunnyYTList.Api.Data;

// Our own count of the units spent. Google Cloud Console has the official one.
public class QuotaUsage
{
    [Key]
    public DateOnly Day { get; set; } // Pacific Time, when Google resets the quota
    public int Units { get; set; }
}
