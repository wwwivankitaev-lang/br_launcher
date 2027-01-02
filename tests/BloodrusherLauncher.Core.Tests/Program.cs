using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using BloodrusherLauncher;

internal static class Program
{
    private static void Equal<T>(T expected, T actual, string name)
    {
        if (!EqualityComparer<T>.Default.Equals(expected, actual))
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private static void Throws<TException>(Action action, string name) where TException : Exception
    {
        try { action(); }
        catch (TException) { return; }
        throw new InvalidOperationException($"{name}: expected {typeof(TException).Name}");
    }

    private static void Near(double expected, double actual, string name, double tolerance = 1e-9)
    {
        if (!double.IsFinite(actual) || Math.Abs(expected - actual) > tolerance)
            throw new InvalidOperationException($"{name}: expected {expected}, got {actual}");
    }

    private static WriteableBitmap CreateSkin(int width = 64, int height = 64, bool slim = false)
    {
        var stride = width * 4;
        var pixels = new byte[stride * height];
        for (var i = 3; i < pixels.Length; i += 4)
            pixels[i] = 255;
        if (slim && width == 64 && height == 64)
            pixels[20 * stride + 54 * 4 + 3] = 0;

        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.WritePixels(new Int32Rect(0, 0, width, height), pixels, stride, 0);
        bitmap.Freeze();
        return bitmap;
    }

    private sealed class BridgeResponseHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> respond;
        public BridgeResponseHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) => this.respond = respond;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(respond(request));
    }

    private static async Task CheckBridgeFlashCallCompatibilityAsync()
    {
        using var api = new BloodrusherApiClient(new BridgeResponseHandler(request =>
        {
            if (request.RequestUri?.AbsolutePath.EndsWith("/phone-verification/request", StringComparison.Ordinal) == true)
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Created)
                {
                    Content = new System.Net.Http.StringContent(
                        "{\"verification_id\":\"verification-id-12345678901234567890123456789012\",\"call_phone\":\"+74950000000\",\"expires_in\":90,\"status\":\"PENDING\",\"resumed\":true}")
                };
            if (request.RequestUri?.AbsolutePath.EndsWith("/phone-verification/status", StringComparison.Ordinal) == true)
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent(
                        "{\"status\":\"CONFIRMED\",\"call_phone\":\"+74950000000\",\"call_number\":\"+74950000000\",\"expires_in\":0,\"expires_at\":\"2027-01-02T00:00:00+00:00\"}")
                };
            return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        }));

        var requested = await api.RequestPhoneVerificationAsync("+79161234567");
        Equal(true, requested.Request is not null, "legacy call_phone accepted");
        Equal("+74950000000", requested.Request!.CallNumber, "legacy call_phone value");
        Equal(90, requested.Request.ExpiresIn, "FlashCall expires_in");

        var status = await api.CheckPhoneVerificationAsync(requested.Request.VerificationId);
        Equal(true, status.Verified, "status response without echoed verification_id");
    }

    private static async Task CheckInlineRecoveryContractsAsync()
    {
        using var api = new BloodrusherApiClient(new BridgeResponseHandler(request =>
        {
            var path = request.RequestUri?.AbsolutePath ?? "";
            if (path.EndsWith("/password-reset/request", StringComparison.Ordinal))
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Accepted)
                {
                    Content = new System.Net.Http.StringContent("{\"verification_id\":\"reset-id-12345678901234567890123456789012\",\"call_number\":\"+74951112233\",\"expires_in\":120,\"status\":\"PENDING\",\"message\":\"FlashCall sent\"}")
                };
            if (path.EndsWith("/recovery/phone/request", StringComparison.Ordinal))
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Accepted)
                {
                    Content = new System.Net.Http.StringContent("{\"verification_id\":\"trusted-id-12345678901234567890123456789012\",\"call_phone\":\"+74952223344\",\"expires_in\":90,\"status\":\"PENDING\"}")
                };
            if (path.EndsWith("/recovery/primary-phone/request", StringComparison.Ordinal))
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Created)
                {
                    Content = new System.Net.Http.StringContent("{\"verification_id\":\"primary-id-12345678901234567890123456789012\",\"call_number\":\"+74953334455\",\"expires_in\":75,\"status\":\"PENDING\"}")
                };
            if (path.EndsWith("/password-reset/confirm", StringComparison.Ordinal))
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent("{\"access_token\":\"access-token\",\"refresh_token\":\"refresh-token\",\"expires_in\":900}")
                };
            return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        }));

        var reset = await api.RequestPasswordResetAsync("+79161234567");
        Equal(true, reset.Request is not null, "password reset returns FlashCall request");
        Equal("+74951112233", reset.Request!.CallNumber, "password reset call number");
        Equal(120, reset.Request.ExpiresIn, "password reset countdown");

        var trusted = await api.RequestTrustedPhoneRecoveryAsync("DEX_TER");
        Equal(true, trusted.Request is not null, "trusted recovery returns FlashCall request");
        Equal("+74952223344", trusted.Request!.CallNumber, "trusted recovery call number");

        var primary = await api.RequestRecoveryPrimaryPhoneAsync("recovery-token", "+79160001122");
        Equal(true, primary.Request is not null, "new primary phone returns FlashCall request");
        Equal("+74953334455", primary.Request!.CallNumber, "new primary phone call number");

        var confirmed = await api.ConfirmPasswordResetAsync(reset.Request!.VerificationId, "correct horse battery staple");
        Equal(true, confirmed.Tokens is not null, "password reset returns session tokens");
        Equal("access-token", confirmed.Tokens!.AccessToken, "password reset access token");
    }

    private static async Task CheckAccountOwnedCharacterContractsAsync()
    {
        const string characterId = "0123456789abcdef0123456789abcdef";
        var skin = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10, 1, 2, 3, 4 };
        var skinBase64 = Convert.ToBase64String(skin);
        var calls = new List<string>();

        using var api = new BloodrusherApiClient(new BridgeResponseHandler(request =>
        {
            var path = request.RequestUri?.AbsolutePath ?? "";
            calls.Add(request.Method.Method + " " + path);

            if (request.Headers.Authorization?.Parameter != "test-access")
                throw new InvalidOperationException("Character requests must carry the active account access token.");

            if (request.Method == HttpMethod.Get && path.EndsWith("/users/me/characters", StringComparison.Ordinal))
            {
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent(
                        "{\"active_character_id\":\"" + characterId + "\",\"characters\":[{\"id\":\"" + characterId +
                        "\",\"name\":\"TestHero\",\"model_type\":\"slim\",\"is_active\":true,\"has_skin\":true,\"skin_png_base64\":\"" +
                        skinBase64 + "\",\"created_at\":\"2027-01-02T10:00:00+00:00\",\"updated_at\":\"2027-01-02T10:00:00+00:00\"}]}")
                };
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/users/me/characters", StringComparison.Ordinal))
            {
                var body = request.Content!.ReadAsStringAsync().GetAwaiter().GetResult();
                if (!body.Contains("\"name\":\"NewHero\"", StringComparison.Ordinal))
                    throw new InvalidOperationException("Create character request must send the requested name.");
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.Created)
                {
                    Content = new System.Net.Http.StringContent(
                        "{\"id\":\"fedcba9876543210fedcba9876543210\",\"name\":\"NewHero\",\"model_type\":\"classic\",\"is_active\":true,\"has_skin\":false,\"skin_png_base64\":null,\"created_at\":\"2027-01-02T10:00:00+00:00\",\"updated_at\":\"2027-01-02T10:00:00+00:00\"}")
                };
            }

            if (request.Method == HttpMethod.Post && path.EndsWith("/activate", StringComparison.Ordinal))
            {
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent("{\"active_character_id\":\"" + characterId + "\"}")
                };
            }

            if (request.Method == HttpMethod.Delete && path.EndsWith("/users/me/characters/" + characterId, StringComparison.Ordinal))
            {
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent("{\"deleted\":true,\"active_character_id\":null}")
                };
            }

            if (request.Method == HttpMethod.Put && path.EndsWith("/skin", StringComparison.Ordinal))
            {
                if (request.Content?.Headers.ContentType?.MediaType != "image/png")
                    throw new InvalidOperationException("Skin upload must use image/png.");
                var uploadedBytes = request.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
                if (!uploadedBytes.SequenceEqual(skin))
                    throw new InvalidOperationException("Skin upload must preserve PNG bytes.");
                if (!request.RequestUri!.Query.Contains("model_type=slim", StringComparison.Ordinal))
                    throw new InvalidOperationException("Skin upload must preserve the player model type.");
                return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.OK)
                {
                    Content = new System.Net.Http.StringContent(
                        "{\"id\":\"" + characterId + "\",\"name\":\"TestHero\",\"model_type\":\"slim\",\"is_active\":true,\"has_skin\":true,\"skin_png_base64\":\"" +
                        skinBase64 + "\",\"created_at\":\"2027-01-02T10:00:00+00:00\",\"updated_at\":\"2027-01-02T10:00:00+00:00\"}")
                };
            }

            return new System.Net.Http.HttpResponseMessage(System.Net.HttpStatusCode.NotFound);
        }));

        var list = await api.GetCharactersAsync("test-access");
        Equal(true, list.Data is not null, "account character list returned");
        Equal(characterId, list.Data!.ActiveCharacterId, "active character belongs to account");
        Equal(1, list.Data.Characters.Count, "account character count");
        Equal("TestHero", list.Data.Characters[0].Name, "server character name");
        Equal("slim", list.Data.Characters[0].ModelType, "server model type");
        Equal(true, list.Data.Characters[0].IsActive, "server active flag");
        Equal(true, list.Data.Characters[0].SkinPng!.SequenceEqual(skin), "skin bytes downloaded from server");

        var created = await api.CreateCharacterAsync("test-access", "NewHero");
        Equal("NewHero", created.Character!.Name, "created character response");
        Equal(true, created.Character.IsActive, "new server character active");

        var activated = await api.ActivateCharacterAsync("test-access", characterId);
        Equal(characterId, activated.ActiveCharacterId, "server character activation");

        var deleted = await api.DeleteCharacterAsync("test-access", characterId);
        Equal(true, deleted.Deleted, "server character deletion");
        Equal<string?>(null, deleted.ActiveCharacterId, "empty account after last character deletion");

        var uploaded = await api.UploadCharacterSkinAsync("test-access", characterId, skin, "slim");
        Equal(true, uploaded.Character is not null, "server skin upload response");
        Equal(true, uploaded.Character!.SkinPng!.SequenceEqual(skin), "uploaded skin is returned from server");
        Equal(true, calls.Count == 5, "all account character endpoints invoked");
    }

    [STAThread]
    private static void Main()
    {
        CheckBridgeFlashCallCompatibilityAsync().GetAwaiter().GetResult();
        CheckInlineRecoveryContractsAsync().GetAwaiter().GetResult();
        CheckAccountOwnedCharacterContractsAsync().GetAwaiter().GetResult();
        Equal(0.98, ResponsiveMetrics.GetCardScale(false), "idle card scale");
        Equal(1.0, ResponsiveMetrics.GetCardScale(true), "hover card scale");
        Equal(1.0, ResponsiveMetrics.GetCardScale(true, false), "disabled card scale");
        Equal(.07, ResponsiveMetrics.ParallaxTravelFraction, "parallax travel fraction");
        Equal(.51, ResponsiveMetrics.ParallaxStrength, "parallax strength");
        Equal(1.03, ResponsiveMetrics.ArtworkScale, "initial artwork scale");
        Equal(1.02, ResponsiveMetrics.ArtworkHoverScale, "hover artwork scale");
        Near(1.785, Math.Abs(ResponsiveMetrics.GetParallaxOffset(0.0, 100.0)), "left-edge parallax travel");
        Equal(0.0, ResponsiveMetrics.GetParallaxOffset(.5, 100.0), "center parallax travel");
        Near(1.785, Math.Abs(ResponsiveMetrics.GetParallaxOffset(1.0, 100.0)), "right-edge parallax travel");
        Equal(0.0, ResponsiveMetrics.GetParallaxOffset(double.NaN, 100.0), "invalid pointer fallback");
        Equal(true, ResponsiveMetrics.ShouldStackColumns(899), "compact columns");
        Equal(false, ResponsiveMetrics.ShouldStackColumns(900), "wide columns");
        Equal(1, ResponsiveMetrics.GetGridColumns(600, 4, 2, 1), "narrow grid");
        Equal(2, ResponsiveMetrics.GetGridColumns(800, 4, 2, 1), "compact grid");
        Equal(4, ResponsiveMetrics.GetGridColumns(1200, 4, 2, 1), "wide grid");
        Equal(1.0, ResponsiveMetrics.GetTypographyScale(0, 0, 1600, 900, .9, 1.16), "unmeasured scale");
        Equal(.9, ResponsiveMetrics.GetTypographyScale(800, 450, 1600, 900, .9, 1.16), "minimum scale");
        Equal(1.16, ResponsiveMetrics.GetTypographyScale(2400, 1400, 1600, 900, .9, 1.16), "maximum scale");

        var defaults = MinecraftSkinViewerState.Default.Normalize();
        Equal(1.0, defaults.ZoomFactor, "default zoom");
        Equal(-18.0, defaults.YawAngle, "default yaw");
        Equal(0.0, defaults.PitchAngle, "default pitch");

        var normalized = new MinecraftSkinViewerState(double.NaN, 540, 120).Normalize();
        Equal(1.0, normalized.ZoomFactor, "non-finite zoom fallback");
        Equal(-180.0, normalized.YawAngle, "wrapped yaw");
        Equal(75.0, normalized.PitchAngle, "clamped pitch");

        // Prepare the expensive pixel meshes on a worker and ensure every
        // Freezable resource can cross to the UI dispatcher safely.
        var classicSkin = CreateSkin();
        var preparedClassic = Task.Run(() => PreparedMinecraftSkin.Prepare(classicSkin)).GetAwaiter().GetResult();
        Equal("classic", preparedClassic.ModelType, "prepared classic skin detection");
        Equal(6, preparedClassic.Parts.Count, "six prepared model parts");
        Equal(true, preparedClassic.Parts.SelectMany(part => part.Faces).All(face => face.Geometry.IsFrozen),
            "all prepared geometry is frozen");
        Equal(true, preparedClassic.Parts.SelectMany(part => part.Faces).All(face => face.Material.IsFrozen),
            "all prepared materials are frozen");

        var viewer = new MinecraftSkinViewer(preparedClassic);
        Equal("classic", viewer.ModelType, "classic skin detection");
        Equal(6, viewer.RenderedPartCount, "six player model parts");
        Equal(64, viewer.SkinSource!.PixelWidth, "initial texture width");
        Equal(64, viewer.SkinSource.PixelHeight, "initial texture height");

        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, viewer));
        Equal(true, viewer.IsViewerRunning, "viewer starts when loaded");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent, viewer));
        Equal(true, viewer.IsViewerRunning, "duplicate loaded event does not create a second lifecycle");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, viewer));
        Equal(false, viewer.IsViewerRunning, "viewer stops when unloaded");
        viewer.RaiseEvent(new RoutedEventArgs(FrameworkElement.UnloadedEvent, viewer));
        Equal(false, viewer.IsViewerRunning, "duplicate unloaded event remains stopped");

        // Page navigation releases the live WPF viewer. Returning to the
        // profile creates a different viewer from the same immutable preparation.
        var firstViewer = viewer;
        var firstHost = new Border { Child = firstViewer };
        var firstPage = new StackPanel();
        firstPage.Children.Add(firstHost);
        firstPage.Children.Remove(firstHost);
        firstHost.Child = null;
        var secondViewer = new MinecraftSkinViewer(preparedClassic);
        var secondHost = new Border { Child = secondViewer };
        var secondPage = new StackPanel();
        secondPage.Children.Add(secondHost);
        Equal(false, ReferenceEquals(firstViewer, secondViewer), "new viewer instance after page navigation");
        Equal(true, ReferenceEquals(preparedClassic.Skin, secondViewer.SkinSource), "prepared bitmap reused");
        Equal(6, secondViewer.RenderedPartCount, "new viewer receives all prepared body parts");

        var snapshot = new MinecraftSkinViewerState(1.12, 151, -42).Normalize();
        viewer.RestoreViewState(snapshot);
        var restored = viewer.CaptureViewState();
        Equal(snapshot.ZoomFactor, restored.ZoomFactor, "restored zoom");
        Equal(snapshot.YawAngle, restored.YawAngle, "restored yaw");
        Equal(snapshot.PitchAngle, restored.PitchAngle, "restored pitch");

        viewer.SetZoomFactor(double.NaN);
        Equal(1.0, viewer.ZoomFactor, "invalid zoom fallback");

        var slimBitmap = CreateSkin(slim: true);
        var slimSkin = Task.Run(() => PreparedMinecraftSkin.Prepare(slimBitmap)).GetAwaiter().GetResult();
        viewer.LoadPreparedSkin(slimSkin);
        Equal("slim", viewer.ModelType, "slim skin detection");
        Equal(6, viewer.RenderedPartCount, "six parts after skin swap");

        for (var i = 0; i < 10; i++)
        {
            var nextBitmap = CreateSkin(slim: i % 2 == 0);
            var nextPrepared = Task.Run(() => PreparedMinecraftSkin.Prepare(nextBitmap)).GetAwaiter().GetResult();
            viewer.LoadPreparedSkin(nextPrepared);
            Equal(6, viewer.RenderedPartCount, $"stable part count after prepared swap {i}");
        }

        var lastValidSkin = viewer.SkinSource;
        var lastValidModelType = viewer.ModelType;
        Throws<ArgumentException>(() => viewer.LoadSkin(CreateSkin(32, 64)), "reject invalid dimensions");
        Equal(lastValidSkin, viewer.SkinSource, "failed skin load preserves current texture");
        Equal(lastValidModelType, viewer.ModelType, "failed skin load preserves current model type");
        Equal(6, viewer.RenderedPartCount, "failed skin load preserves current geometry");

        Console.WriteLine("All responsive, viewer-state, skin validation and WPF 3D model smoke checks passed.");
    }
}
