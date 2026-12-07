using Hotel.Core.Enums;
namespace Hotel.Core.Entities;
public class RoomImage
{
    public int Id { get; set; }
    public int RoomTypeId { get; set; }
    public string ImagePath { get; set; } = string.Empty;
    public bool IsMain { get; set; }

    public RoomType RoomType { get; set; } = null!;
}