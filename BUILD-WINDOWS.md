# Build H-mobileEdite

Use the existing checkout. Install .NET SDK 8.0.x (tested 8.0.428), Windows x64 and Inno Setup 7.1.1. Initial restore and self-contained publish require NuGet access. In PowerShell at repository root run

```powershell
dotnet build HMobileEdite.sln -c Release
dotnet test src/HMobileEdite.Tests -c Release --no-build
dotnet publish src/HMobileEdite -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -o installer/publish
ISCC.exe installer/h-mobileedite.iss
```

Linux can cross-compile the same solution. Use HMobileEdite.Linux.slnf for Core and tests alone. WPF runtime needs Windows.

## Sign the installer

Use a protected code-signing key outside the repository. For a local test certificate run the following with OpenSSL and osslsigncode in a private working directory. Adjust paths to the unsigned installer. Use a fresh output filename.

```sh
openssl req -new -newkey rsa:3072 -x509 -days 730 -subj '/CN=Eng. Hayder Fuad' -addext extendedKeyUsage=codeSigning -addext keyUsage=digitalSignature -keyout sign.key -out cert.pem
osslsigncode sign -certs cert.pem -key sign.key -h sha256 -n H-mobileEdite -in /path/to/installer/output/setup.exe -out setup.exe
osslsigncode verify -CAfile cert.pem -in setup.exe
```

Verification here explicitly trusts the test certificate. Windows does not automatically trust it. For distribution use an owner-controlled CA-issued certificate and trusted timestamp.

## Android companion

Use Linux or WSL with JDK 21 and Android SDK platform 35 and Build Tools 35.0.0. Create your own long-lived keystore once outside Git, store its password securely and keep an encrypted backup. The provided test APK uses a temporary project key. A different key requires uninstalling the old APK first, which can remove app data. Use the same owner key for subsequent releases.

```bash
export KEYSTORE="$HOME/hm-owner.p12"
keytool -genkeypair -keystore "$KEYSTORE" -alias companion -keyalg RSA -keysize 3072 -validity 10000 -dname "CN=Eng. Hayder Fuad"
read -rs -p "Keystore password " KS_PASS
export KS_PASS
export ANDROID_JAR="$ANDROID_HOME/platforms/android-35/android.jar"
export TOOLS="$ANDROID_HOME/build-tools/35.0.0"
export OUTPUT="$HOME/H-mobileEdite.apk"
bash companion/build.sh
unset KS_PASS
"$TOOLS/aapt" dump badging "$OUTPUT"
"$TOOLS/apksigner" verify --verbose --print-certs "$OUTPUT"
```

Run Get-FileHash -Algorithm SHA256 for each final artifact. Test on spare phones before publishing. Verify authorization, denylist, freeze read-back and undo, failed transfers, cancellation, tampered pins, network interruption, storage limits and installer removal. Do not attach signing secrets, original vendor artifacts or build folders to the source repository.

## Validation note

The x64 installer compiled and its Authenticode signature verified with the supplied public certificate as the explicit trust anchor. In the Linux test environment Wine reported only x64 support. Inno Setup 7 requires x86 compatibility as well and aborted before installation. Windows installation and removal remain unverified.
