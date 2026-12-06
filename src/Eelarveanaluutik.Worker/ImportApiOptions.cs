namespace Eelarveanaluutik.Worker;

public class ImportApiOptions
{
    public string BaseUrl { get; set; } = "http://localhost:5151/";
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}
