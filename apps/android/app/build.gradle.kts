import java.util.Properties

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

// Release signing is read from a file that lives outside the repository.
// Without it, release builds fall back to the debug key (fine for local testing only).
val keystorePropertiesFile = File(
    providers.environmentVariable("LINTUMI_KEYSTORE_PROPERTIES")
        .orElse(providers.systemProperty("user.home").map { "$it/.lintumi-android/keystore.properties" })
        .get(),
)
val keystoreProperties = Properties().apply {
    if (keystorePropertiesFile.isFile) keystorePropertiesFile.inputStream().use { load(it) }
}
val hasReleaseKeystore = keystoreProperties.getProperty("storeFile") != null

// One number for every app: the VERSION file at the root of the repository.
val appVersion = providers.fileContents(rootProject.layout.projectDirectory.file("../../VERSION")).asText.get().trim()
val versionParts = Regex("""(\d+)\.(\d{1,2})\.(\d{1,2})""").matchEntire(appVersion)?.destructured?.toList()?.map(String::toInt)
    ?: error("VERSION must be x.y.z, with y and z up to 99")

android {
    namespace = "com.lintumi.app"
    compileSdk = 37

    defaultConfig {
        applicationId = "com.lintumi.app"
        minSdk = 29
        targetSdk = 37
        // 0.2.0 is 200, 1.2.3 is 10203: the same as the Mac's build number.
        versionCode = versionParts[0] * 10_000 + versionParts[1] * 100 + versionParts[2]
        versionName = appVersion
        buildConfigField("String", "DEFAULT_SERVER_URL", "\"https://lintumi.com\"")
        // Empty hides "Continue with Google": only the release key has an OAuth client.
        buildConfigField("String", "GOOGLE_WEB_CLIENT_ID", "\"\"")
        buildConfigField("String", "SOURCE_URL", "\"https://github.com/christiancuri/lintumi\"")
    }

    signingConfigs {
        if (hasReleaseKeystore) {
            create("release") {
                storeFile = File(keystoreProperties.getProperty("storeFile"))
                storePassword = keystoreProperties.getProperty("storePassword")
                keyAlias = keystoreProperties.getProperty("keyAlias")
                keyPassword = keystoreProperties.getProperty("keyPassword")
            }
        }
    }

    buildTypes {
        debug {
            // Installs next to the release app (separate data and session), e.g. for local testing.
            applicationIdSuffix = ".debug"
            // Reaches a local API through `adb reverse tcp:3100 tcp:3100`.
            buildConfigField("String", "DEFAULT_SERVER_URL", "\"http://localhost:3100\"")
        }
        release {
            // The OAuth client of type "Web application", also in the API's GOOGLE_CLIENT_IDS. It is public.
            buildConfigField(
                "String", "GOOGLE_WEB_CLIENT_ID",
                "\"156727203410-em5fb86ve1ckldqp47np3rt4ob3asuks.apps.googleusercontent.com\"",
            )
            isMinifyEnabled = true
            isShrinkResources = true
            proguardFiles(getDefaultProguardFile("proguard-android-optimize.txt"), "proguard-rules.pro")
            signingConfig = if (hasReleaseKeystore) {
                signingConfigs.getByName("release")
            } else {
                signingConfigs.getByName("debug")
            }
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }

    buildFeatures {
        compose = true
        buildConfig = true
    }

    packaging {
        resources.excludes += setOf("/META-INF/{AL2.0,LGPL2.1}", "/META-INF/*.version")
    }

    // The language can be changed inside the app, so Play must always deliver both.
    bundle { language { enableSplit = false } }

    dependenciesInfo {
        includeInApk = false
        includeInBundle = false
    }
}

dependencies {
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.lifecycle.process)
    implementation(libs.androidx.datastore.preferences)
    implementation(libs.androidx.navigation.compose)
    implementation(libs.androidx.work.runtime)
    implementation(libs.kotlinx.coroutines.android)
    implementation(libs.kotlinx.serialization.json)

    implementation(platform(libs.compose.bom))
    implementation(libs.compose.ui)
    implementation(libs.compose.animation)
    implementation(libs.compose.material3)
    implementation(libs.compose.material.icons)
    implementation(libs.compose.ui.tooling.preview)
    debugImplementation(libs.compose.ui.tooling)

    implementation(libs.okhttp)
    debugImplementation(libs.okhttp.logging)
    implementation(libs.zxing.android)
    implementation(libs.androidx.credentials)
    implementation(libs.androidx.credentials.play)
    implementation(libs.googleid)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)
}

// `./gradlew dist` builds the release APK and copies it to dist/lintumi-<version>.apk.
tasks.register<Copy>("dist") {
    val apkName = "lintumi-${android.defaultConfig.versionName}.apk"
    val signedWithReleaseKey = hasReleaseKeystore
    group = "distribution"
    description = "Builds the signed release APK into dist/."
    dependsOn("assembleRelease")
    from(layout.buildDirectory.dir("outputs/apk/release")) {
        include("*.apk")
        rename { apkName }
    }
    into(rootProject.layout.projectDirectory.dir("dist"))
    doFirst {
        if (!signedWithReleaseKey) {
            logger.warn("No release keystore found: the APK in dist/ is signed with the debug key.")
        }
    }
}
