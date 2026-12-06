namespace Eelarveanaluutik.Contracts;

public record ImportProgressDto(Guid ImportId, int Processed, int Total, int Failed, string Status);
