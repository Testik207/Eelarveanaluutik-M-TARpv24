using System.ComponentModel.DataAnnotations;

namespace Eelarveanaluutik.Contracts;

public class CategoryRequest
{
    [Required, StringLength(80)]
    public string Name { get; set; } = string.Empty;
}
