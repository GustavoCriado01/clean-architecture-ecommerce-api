namespace Store.Application.Admin.Dtos;

/// <summary>Dados para configurar o 2FA: segredo manual + URI do QR Code.</summary>
public sealed record TwoFactorSetupDto(string Secret, string OtpAuthUri);

/// <summary>Códigos de backup gerados na ativação — exibidos UMA única vez.</summary>
public sealed record TwoFactorConfirmedDto(IReadOnlyList<string> BackupCodes);
