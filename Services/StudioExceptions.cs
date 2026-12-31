namespace StudioManagement.Services;

// İstek geçerli ama mevcut durumla çakışıyor (oturum dolu, üye zaten kayıtlı, aidat zaten ödenmiş): 409.
public class ConflictException(string message) : Exception(message);

// Kart ödeme sağlayıcısı tarafından reddedildi: 402.
public class PaymentDeclinedException(string message) : Exception(message);
