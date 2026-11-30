plugins {
    id("com.android.application")
    id("dev.flutter.flutter-gradle-plugin")
}

// Only public Firebase client settings become Android resources. Server secrets
// in the shared .env are never copied to the application.
val envFile = rootProject.file("../../.env")
val localEnv = if (envFile.exists()) envFile.readLines().mapNotNull { raw ->
    val line = raw.trim()
    val separator = line.indexOf('=')
    if (line.startsWith("#") || separator <= 0) null
    else line.substring(0, separator).trim() to
        line.substring(separator + 1).trim().removeSurrounding("\"").removeSurrounding("'")
}.toMap() else emptyMap()

fun firebaseSetting(key: String): String =
    providers.environmentVariable(key).orNull ?: localEnv[key]
    ?: throw GradleException("Configure $key no .env da raiz ou no ambiente.")

android {
    namespace = "br.com.redepatas.redepatas"
    compileSdk = flutter.compileSdkVersion
    ndkVersion = flutter.ndkVersion

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    defaultConfig {
        // Equivalent to the resources normally produced from google-services.json.
        resValue("string", "project_id", firebaseSetting("FIREBASE_PROJECT_ID"))
        resValue("string", "google_app_id", firebaseSetting("FIREBASE_ANDROID_APP_ID"))
        resValue("string", "google_api_key", firebaseSetting("FIREBASE_API_KEY"))
        resValue("string", "gcm_defaultSenderId", firebaseSetting("FIREBASE_MESSAGING_SENDER_ID"))
        resValue("string", "google_storage_bucket", firebaseSetting("FIREBASE_STORAGE_BUCKET"))
        // TODO: Specify your own unique Application ID (https://developer.android.com/studio/build/application-id.html).
        applicationId = "br.com.redepatas.redepatas"
        // You can update the following values to match your application needs.
        // For more information, see: https://flutter.dev/to/review-gradle-config.
        minSdk = flutter.minSdkVersion
        targetSdk = flutter.targetSdkVersion
        // Uses the version code from pubspec.yaml. When using split APKs, 1000 * ABI_VERSION
        // is added automatically by Flutter. (https://developer.android.com/studio/build/configure-apk-splits#configure-APK-versions)
        // You can force using the value of versionCode by specifying the `-P force-version-code-ignoring-abi=true`
        // flag during build.
        versionCode = flutter.versionCode
        versionName = flutter.versionName
    }

    buildFeatures {
        resValues = true
    }

    buildTypes {
        release {
            // TODO: Add your own signing config for the release build.
            // Signing with the debug keys for now, so `flutter run --release` works.
            signingConfig = signingConfigs.getByName("debug")
        }
    }
}

kotlin {
    compilerOptions {
        jvmTarget = org.jetbrains.kotlin.gradle.dsl.JvmTarget.JVM_17
    }
}

flutter {
    source = "../.."
}
