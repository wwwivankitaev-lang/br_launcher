using System.Windows;
using System.Windows.Media;

namespace BloodrusherLauncher;

public partial class RecoveryWindow : Window
{
 private readonly BloodrusherApiClient api = new();
 private string? resetVerificationId;
 private string? recoveryToken;
 private string? recoveryVerificationId;
 private bool resetVerified;
 private bool recoveryVerified;
 public AuthTokens? ResultTokens { get; private set; }

 public RecoveryWindow()
 {
  InitializeComponent();
  Closed += (_, _) => api.Dispose();
 }

 private async void ResetRequest_Click(object sender, RoutedEventArgs e)
 {
  var phone = ResetPhoneBox.Text.Trim();
  if (!ValidPhone(phone)) { Status("Введите номер в формате +79991234567.", false); return; }
  try
  {
   var r = await api.RequestPhoneVerificationAsync(phone, "password_reset");
   resetVerificationId = r.VerificationId;
   resetVerified = false;
   ResetCheckButton.IsEnabled = r.Ok;
   ResetCompleteButton.IsEnabled = false;
   Status(r.Message, r.Ok);
  }
  catch (Exception ex) { Status("Не удалось запросить FlashCall: " + ex.Message, false); }
 }

 private async void ResetCheck_Click(object sender, RoutedEventArgs e)
 {
  if (resetVerificationId is null) return;
  try
  {
   var r = await api.CheckPhoneVerificationAsync(resetVerificationId);
   resetVerified = r.Verified;
   ResetCompleteButton.IsEnabled = resetVerified;
   Status(r.Message, r.Verified);
  }
  catch (Exception ex) { Status("Ошибка проверки: " + ex.Message, false); }
 }

 private async void ResetComplete_Click(object sender, RoutedEventArgs e)
 {
  var password = ResetPasswordBox.Password;
  if (!resetVerified || resetVerificationId is null) { Status("Сначала подтвердите номер.", false); return; }
  if (password.Length < 10) { Status("Пароль должен содержать не менее 10 символов.", false); return; }
  try
  {
   var r = await api.ConfirmPasswordResetAsync(resetVerificationId, password);
   Status(r.Message, r.Ok);
   if (r.Ok) { DialogResult = false; Close(); }
  }
  catch (Exception ex) { Status("Не удалось изменить пароль: " + ex.Message, false); }
 }

 private async void RecoveryStart_Click(object sender, RoutedEventArgs e)
 {
  var username = RecoveryUsernameBox.Text.Trim();
  var key = RecoveryKeyBox.Text.Trim();
  if (username.Length < 3 || key.Length < 32) { Status("Проверьте имя пользователя и Recovery Key.", false); return; }
  try
  {
   var r = await api.StartRecoveryWithKeyAsync(username, key);
   recoveryToken = r.RecoveryToken;
   RecoveryRequestButton.IsEnabled = recoveryToken is not null;
   Status(r.Message, recoveryToken is not null);
  }
  catch (Exception ex) { Status("Не удалось начать восстановление: " + ex.Message, false); }
 }

 private async void RecoveryRequest_Click(object sender, RoutedEventArgs e)
 {
  if (recoveryToken is null) return;
  var phone = RecoveryPhoneBox.Text.Trim();
  if (!ValidPhone(phone)) { Status("Введите новый номер в формате +79991234567.", false); return; }
  try
  {
   var r = await api.RequestRecoveryPrimaryPhoneAsync(recoveryToken, phone);
   recoveryVerificationId = r.VerificationId;
   RecoveryCheckButton.IsEnabled = r.Ok;
   Status(r.Message, r.Ok);
  }
  catch (Exception ex) { Status("Не удалось запросить подтверждение: " + ex.Message, false); }
 }

 private async void RecoveryCheck_Click(object sender, RoutedEventArgs e)
 {
  if (recoveryVerificationId is null) return;
  try
  {
   var r = await api.CheckPhoneVerificationAsync(recoveryVerificationId);
   recoveryVerified = r.Verified;
   RecoveryCompleteButton.IsEnabled = recoveryVerified;
   Status(r.Message, r.Verified);
  }
  catch (Exception ex) { Status("Ошибка проверки: " + ex.Message, false); }
 }

 private async void RecoveryComplete_Click(object sender, RoutedEventArgs e)
 {
  var password = RecoveryPasswordBox.Password;
  if (recoveryToken is null || recoveryVerificationId is null || !recoveryVerified)
  { Status("Завершите подтверждение нового основного номера.", false); return; }
  if (password.Length < 10) { Status("Пароль должен содержать не менее 10 символов.", false); return; }
  try
  {
   var r = await api.CompleteRecoveryAsync(recoveryToken, password, recoveryVerificationId);
   if (r.Tokens is null) { Status(r.Message, false); return; }
   ResultTokens = r.Tokens;
   if (!string.IsNullOrWhiteSpace(r.Tokens.RecoveryKey))
   {
    var keyDialog = new RecoveryKeyDialog(r.Tokens.RecoveryKey) { Owner = this };
    var saved = keyDialog.ShowDialog() == true;
    if (saved) await api.AcknowledgeRecoveryKeyAsync(r.Tokens.AccessToken);
   }
   Status(r.Message, true);
   DialogResult = true;
   Close();
  }
  catch (Exception ex) { Status("Не удалось завершить восстановление: " + ex.Message, false); }
 }

 private static bool ValidPhone(string phone) => phone.Length == 12 && phone.StartsWith("+", StringComparison.Ordinal);
 private void Status(string message, bool good)
 {
  StatusText.Text = message;
  StatusText.Foreground = new SolidColorBrush((Color)ColorConverter.ConvertFromString(good ? "#FF79C99A" : "#FFFF8790"));
 }
}