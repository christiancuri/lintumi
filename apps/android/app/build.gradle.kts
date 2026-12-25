import com.android.build.api.artifact.SingleArtifact
import com.android.build.api.dsl.VariantDimension
import groovy.json.JsonSlurper
import java.io.ByteArrayOutputStream
import java.util.Properties
import java.util.zip.ZipEntry
import java.util.zip.ZipFile
import java.util.zip.ZipOutputStream

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
}

// Signing keys are read from files that live outside the repository.
fun signingProperties(variable: String, name: String): Properties {
    val path = providers.environmentVariable(variable)
        .orElse(providers.systemProperty("user.home").map { "$it/.lintumi-android/$name" })
    val file = File(path.get())
    return Properties().apply { if (file.isFile) file.inputStream().use { load(it) } }
}

// The app key signs the APK. Without it, release builds fall back to the debug key (fine for local testing only).
val keystoreProperties = signingProperties("LINTUMI_KEYSTORE_PROPERTIES", "keystore.properties")
val hasReleaseKeystore = keystoreProperties.getProperty("storeFile") != null
// The upload key signs the bundle for Google Play, which signs what users get with the app key.
val uploadProperties = signingProperties("LINTUMI_UPLOAD_PROPERTIES", "upload.properties")
val hasUploadKeystore = uploadProperties.getProperty("storeFile") != null

// The Firebase client file, never committed. Without it the app builds and works, but nothing wakes it up.
val firebaseJson = providers.fileContents(layout.projectDirectory.file("google-services.json")).asText.orNull

/** Empty fields when the file is missing, or has no client for this package. */
fun VariantDimension.firebaseFields(packageName: String) {
    val json = firebaseJson?.let { JsonSlurper().parseText(it) as Map<*, *> }
    val project = json?.get("project_info") as? Map<*, *>
    val clients = (json?.get("client") as? List<*>).orEmpty().map { it as Map<*, *> }
    fun Map<*, *>.info() = get("client_info") as Map<*, *>
    val client = clients.find { (it.info()["android_client_info"] as? Map<*, *>)?.get("package_name") == packageName }
    val key = (client?.get("api_key") as? List<*>)?.firstOrNull() as? Map<*, *>
    val values = mapOf(
        "FIREBASE_PROJECT_ID" to project?.get("project_id"),
        "FIREBASE_SENDER_ID" to project?.get("project_number"),
        "FIREBASE_APP_ID" to client?.info()?.get("mobilesdk_app_id"),
        "FIREBASE_API_KEY" to key?.get("current_key"),
    )
    val complete = values.values.all { it != null }
    values.forEach { (name, value) -> buildConfigField("String", name, "\"${if (complete) value else ""}\"") }
}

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
            firebaseFields("com.lintumi.app.debug")
        }
        release {
            // The OAuth client of type "Web application", also in the API's GOOGLE_CLIENT_IDS. It is public.
            buildConfigField(
                "String", "GOOGLE_WEB_CLIENT_ID",
                "\"156727203410-em5fb86ve1ckldqp47np3rt4ob3asuks.apps.googleusercontent.com\"",
            )
            firebaseFields("com.lintumi.app")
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

    // Google Play warns about libraries with known problems. The APK stays free of a block only Google can read.
    dependenciesInfo {
        includeInApk = false
        includeInBundle = true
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
    implementation(libs.zxing.android)
    implementation(libs.androidx.credentials)
    implementation(libs.androidx.credentials.play)
    implementation(libs.googleid)
    implementation(libs.firebase.messaging)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)
}

/** A build type has one key for the APK and the bundle, so the finished bundle is signed again with the upload key. */
abstract class SignBundle : DefaultTask() {
    @get:InputFile @get:PathSensitive(PathSensitivity.NONE) abstract val bundle: RegularFileProperty
    @get:InputFile @get:PathSensitive(PathSensitivity.NONE) abstract val keystore: RegularFileProperty
    @get:Input abstract val alias: Property<String>
    @get:Internal abstract val storePassword: Property<String>
    @get:Internal abstract val keyPassword: Property<String>
    @get:OutputFile abstract val signed: RegularFileProperty
    @get:Inject abstract val exec: ExecOperations

    @TaskAction
    fun sign() {
        val output = signed.get().asFile
        val oldSignature = Regex("META-INF/(MANIFEST\\.MF|[^/]+\\.(SF|RSA|DSA|EC))")
        ZipFile(bundle.get().asFile).use { zip ->
            ZipOutputStream(output.outputStream().buffered()).use { out ->
                for (entry in zip.entries().asSequence().filterNot { oldSignature.matches(it.name) }) {
                    out.putNextEntry(ZipEntry(entry.name).apply { time = entry.time })
                    zip.getInputStream(entry).use { it.copyTo(out) }
                    out.closeEntry()
                }
            }
        }
        // The passwords go through the environment, since any program can read a command line.
        exec.exec {
            environment("STORE_PASSWORD", storePassword.get())
            environment("KEY_PASSWORD", keyPassword.get())
            commandLine(
                File(System.getProperty("java.home"), "bin/jarsigner").path, "-sigalg", "SHA256withRSA", "-digestalg", "SHA-256",
                "-keystore", keystore.get().asFile.path, "-storepass:env", "STORE_PASSWORD", "-keypass:env", "KEY_PASSWORD",
                output.path, alias.get(),
            )
            standardOutput = ByteArrayOutputStream()
        }
    }
}

if (hasUploadKeystore) {
    androidComponents.onVariants(androidComponents.selector().withBuildType("release")) { variant ->
        val sign = tasks.register<SignBundle>("signReleaseBundleForUpload") {
            keystore = File(uploadProperties.getProperty("storeFile"))
            alias = uploadProperties.getProperty("keyAlias")
            storePassword = uploadProperties.getProperty("storePassword")
            keyPassword = uploadProperties.getProperty("keyPassword")
        }
        variant.artifacts.use(sign).wiredWithFiles(SignBundle::bundle, SignBundle::signed).toTransform(SingleArtifact.BUNDLE)
    }
}

/** Fails before anything is built, so a file in dist/ is never signed with the wrong key. */
fun requireKey(name: String, present: Boolean, problem: String) = tasks.register(name) {
    doLast { if (!present) throw GradleException(problem) }
}
val requireAppKey = requireKey(
    "requireAppKey", hasReleaseKeystore,
    "The app key is missing: ~/.lintumi-android/keystore.properties, or the file in LINTUMI_KEYSTORE_PROPERTIES. Nothing was built.",
)
val requireUploadKey = requireKey(
    "requireUploadKey", hasUploadKeystore,
    "The upload key is missing: ~/.lintumi-android/upload.properties, or the file in LINTUMI_UPLOAD_PROPERTIES. " +
        "Google Play only takes bundles signed with it, so no other key is used.",
)

// `./gradlew dist` builds the release APK and copies it to dist/lintumi-<version>.apk.
tasks.register<Copy>("dist") {
    val apkName = "lintumi-${android.defaultConfig.versionName}.apk"
    group = "distribution"
    description = "Builds the signed release APK into dist/."
    dependsOn(requireAppKey)
    if (hasReleaseKeystore) dependsOn("assembleRelease")
    from(layout.buildDirectory.dir("outputs/apk/release")) {
        include("*.apk")
        rename { apkName }
    }
    into(rootProject.layout.projectDirectory.dir("dist"))
    val push = firebaseJson != null
    doLast { if (!push) logger.warn("No google-services.json: this build cannot be woken up by linked devices.") }
}

// `./gradlew playBundle` builds the bundle for Google Play and copies it to dist/lintumi-<version>.aab.
tasks.register<Copy>("playBundle") {
    val bundleName = "lintumi-${android.defaultConfig.versionName}.aab"
    group = "distribution"
    description = "Builds the bundle for Google Play, signed with the upload key, into dist/."
    dependsOn(requireUploadKey)
    if (hasUploadKeystore) dependsOn("bundleRelease")
    from(layout.buildDirectory.dir("outputs/bundle/release")) {
        include("*.aab")
        rename { bundleName }
    }
    into(rootProject.layout.projectDirectory.dir("dist"))
    val push = firebaseJson != null
    doLast { if (!push) logger.warn("No google-services.json: this build cannot be woken up by linked devices.") }
}
