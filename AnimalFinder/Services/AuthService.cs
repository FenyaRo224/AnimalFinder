using AnimalFinder.Models;
using Supabase.Gotrue;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace AnimalFinder.Services
{
    public class AuthService
    {
        private readonly Supabase.Client _client = SupabaseService.Client;
        private readonly UserService _userService = new UserService();
        private readonly StorageService _storage = new StorageService();

        private static string PendingFilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnimalFinder", "pending_profiles.json");

        private record PendingProfile(string Email, string DisplayName, string Phone, string LocalPhotoPath);

        public async Task<bool> RegisterWithProfileAsync(string email, string password, string displayName, string phone, string avatarPath)
        {
            try
            {
                var options = new Supabase.Gotrue.SignUpOptions
                {
                    RedirectTo = "https://example.com/auth/confirmed"
                };

                var session = await _client.Auth.SignUp(email, password, options);

                if (session?.User == null)
                {
                    MessageBox.Show("Регистрация не завершилась: сервер не вернул пользователя.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }

                SavePendingProfile(new PendingProfile(
                    email.Trim().ToLowerInvariant(),
                    displayName?.Trim() ?? "",
                    phone?.Trim() ?? "",
                    avatarPath ?? ""
                ));

                MessageBox.Show(
                    "Аккаунт создан! Проверьте почту и подтвердите email.\n\nПосле подтверждения войдите — профиль будет загружен.",
                    "Регистрация успешна",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Register error: " + ex.ToString());
                string message = ex.Message.ToLowerInvariant();
                if (message.Contains("already") || message.Contains("duplicate"))
                    MessageBox.Show("Этот email уже зарегистрирован.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else if (message.Contains("rate_limit"))
                    MessageBox.Show("Слишком много попыток. Подождите минуту.", "Лимит", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                else
                    MessageBox.Show("Ошибка регистрации. Проверьте интернет и данные.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);

                return false;
            }
        }

        public async Task<bool> LoginAsync(string email, string password)
        {
            try
            {
                var session = await _client.Auth.SignIn(email, password);
                if (session?.User == null)
                {
                    MessageBox.Show("Неверный email или пароль!", "Ошибка входа", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return false;
                }

                var userId = session.User.Id;
                var emailFromSupabase = session.User.Email?.Trim().ToLowerInvariant() ?? "";

                // Переносим данные из pending в profiles при первом входе
                await UpdateProfileFromPendingAsync(userId, emailFromSupabase);

                return true;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Login error: " + ex);
                MessageBox.Show("Не удалось войти. Проверьте интернет и данные.", "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }
        }

        private void SavePendingProfile(PendingProfile p)
        {
            try
            {
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AnimalFinder");
                Directory.CreateDirectory(folder);
                var filePath = Path.Combine(folder, "pending_profiles.json");

                Dictionary<string, PendingProfile> map = new();
                if (File.Exists(filePath))
                {
                    var json = File.ReadAllText(filePath);
                    if (!string.IsNullOrWhiteSpace(json))
                        map = JsonSerializer.Deserialize<Dictionary<string, PendingProfile>>(json) ?? new();
                }

                map[p.Email] = p;

                var jsonToWrite = JsonSerializer.Serialize(map, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(filePath, jsonToWrite);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("SavePendingProfile error: " + ex);
            }
        }

        private PendingProfile? PopPendingProfile(string email)
        {
            try
            {
                if (!File.Exists(PendingFilePath)) return null;

                var json = File.ReadAllText(PendingFilePath);
                if (string.IsNullOrWhiteSpace(json)) return null;

                var map = JsonSerializer.Deserialize<Dictionary<string, PendingProfile>>(json) ?? new();

                var normalizedKey = email.Trim().ToLowerInvariant();

                if (!map.TryGetValue(normalizedKey, out var profile))
                    return null;

                map.Remove(normalizedKey);
                File.WriteAllText(PendingFilePath, JsonSerializer.Serialize(map));

                return profile;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("PopPendingProfile error: " + ex);
                return null;
            }
        }

        private async Task UpdateProfileFromPendingAsync(string userId, string email)
        {
            var pending = PopPendingProfile(email);
            if (pending == null)
            {
                System.Diagnostics.Debug.WriteLine("Нет pending данных для email: " + email);
                return;
            }

            string avatarUrl = null;

            if (!string.IsNullOrEmpty(pending.LocalPhotoPath) && File.Exists(pending.LocalPhotoPath))
            {
                try
                {
                    var ext = Path.GetExtension(pending.LocalPhotoPath);
                    var fileName = $"avatars/{userId}{ext}";
                    avatarUrl = await _storage.UploadFileAsync(pending.LocalPhotoPath, "photos", fileName);
                    System.Diagnostics.Debug.WriteLine("Аватар загружен: " + avatarUrl);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Debug.WriteLine("Ошибка загрузки аватара: " + ex.Message);
                }
            }

            var profileUpdate = new AnimalFinder.Models.User
            {
                Id = userId,
                DisplayName = pending.DisplayName,
                Phone = pending.Phone,
                AvatarUrl = avatarUrl
            };

            var success = await _userService.UpsertAsync(profileUpdate);

            if (success)
            {
                System.Diagnostics.Debug.WriteLine($"Профиль обновлён для {userId}: имя={pending.DisplayName}, телефон={pending.Phone}, аватар={avatarUrl}");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine($"Ошибка обновления профиля для {userId}");
            }
        }

        public async Task LogoutAsync()
        {
            try { await _client.Auth.SignOut(); }
            catch { }
        }

        public AnimalFinder.Models.User? GetCurrentUser()
        {
            var u = _client.Auth.CurrentUser;
            if (u == null) return null;
            var id = u.Id;
            if (string.IsNullOrEmpty(id)) return null;

            return new AnimalFinder.Models.User
            {
                Id = id,
                Email = u.Email ?? string.Empty
            };
        }
    }
}