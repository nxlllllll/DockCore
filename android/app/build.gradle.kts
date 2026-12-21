import java.net.URI

plugins {
    alias(libs.plugins.android.application)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.pitest.android)
}

fun apiBaseUrl(property: String, defaultValue: String, allowHttp: Boolean): String {
    val value: String = providers.gradleProperty(property).orElse(defaultValue).get()
    if (value.isEmpty())
        return "\"\""

    URI(value).validate(property = property, allowHttp = allowHttp)
    return "\"${value.trimEnd('/')}\""
}

fun URI.validate(property: String, allowHttp: Boolean) {
    require(scheme == "https" || (allowHttp && scheme == "http")) {
        "Invalid protocol for $property."
    }
    require(host != null) {
        "$property must include a host."
    }
    require(rawUserInfo == null) {
        "$property must not contain user information."
    }
    require(port == -1 || port in 1..65535) {
        "Invalid port for $property."
    }
    require(rawQuery == null && rawFragment == null) {
        "$property must not contain a query or fragment."
    }
}

android {
    namespace = "com.dev.dockcore"
    compileSdk {
        version = release(37)
    }

    defaultConfig {
        applicationId = "com.dev.dockcore"
        minSdk = 26
        targetSdk = 37
        versionCode = 1
        versionName = "1.0"

        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    buildTypes {
        debug {
            applicationIdSuffix = ".debug"
            buildConfigField(
                "String", "API_BASE_URL",
                apiBaseUrl(property = "dockcore.debugUrl", defaultValue = "http://10.0.2.2:5000", allowHttp = true)
            )
        }
        release {
            buildConfigField(
                "String", "API_BASE_URL",
                apiBaseUrl(property = "dockcore.releaseUrl", defaultValue = "", allowHttp = false)
            )
            optimization {
                enable = true
                packageScope = setOf("androidx.**", "kotlin.**", "kotlinx.**")
            }
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }
    buildFeatures {
        buildConfig = true
        compose = true
    }

    sourceSets.getByName("test").resources.directories.add(
        rootProject.file("../contracts/sdui/v1").absolutePath
    )
}

pitest {
    pitestVersion.set(libs.versions.pitest)
    targetClasses.set(setOf("com.dev.dockcore.*"))
    threads.set(1)
    outputFormats.set(setOf("XML", "HTML"))
    timestampedReports.set(false)
}

dependencies {
    implementation(project(":core-common"))
    implementation(project(":core-sdui"))

    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.activity.compose)
    implementation(libs.androidx.compose.material3)
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.ui.graphics)
    implementation(libs.androidx.compose.ui.tooling.preview)
    implementation(libs.androidx.core.ktx)
    implementation(libs.androidx.lifecycle.runtime.ktx)
    implementation(libs.androidx.lifecycle.runtime.compose)
    implementation(libs.androidx.lifecycle.viewmodel.compose)
    implementation(libs.androidx.navigation.compose)

    implementation(platform(libs.koin.bom))
    implementation(libs.koin.android)
    implementation(libs.koin.androidx.compose)

    implementation(libs.coil.compose)
    implementation(libs.coil.svg)
    implementation(libs.coil.network.ktor3)

    implementation(platform(libs.ktor.bom))
    implementation(libs.ktor.client.core)
    implementation(libs.ktor.client.okhttp)
    implementation(libs.ktor.client.content.negotiation)
    implementation(libs.ktor.serialization.kotlinx.json)
    implementation(libs.ktor.client.logging)

    implementation(libs.kotlinx.serialization.json)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)
    testImplementation(libs.koin.test)
    testImplementation(libs.koin.test.junit4)
    testImplementation(libs.ktor.client.mock)
    testImplementation(libs.mockwebserver3)

    androidTestImplementation(platform(libs.androidx.compose.bom))
    androidTestImplementation(platform(libs.ktor.bom))
    androidTestImplementation(libs.ktor.client.mock)
    androidTestImplementation(libs.mockwebserver3)
    androidTestImplementation(libs.androidx.compose.ui.test.junit4)
    androidTestImplementation(libs.androidx.espresso.core)
    androidTestImplementation(libs.androidx.junit)
    debugImplementation(libs.androidx.compose.ui.test.manifest)
    debugImplementation(libs.androidx.compose.ui.tooling)
}
