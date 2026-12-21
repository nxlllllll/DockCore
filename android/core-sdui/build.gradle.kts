import java.io.File
import org.gradle.api.tasks.PathSensitivity
import pl.droidsonroids.gradle.pitest.PitestTask

plugins {
    alias(libs.plugins.android.library)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
    alias(libs.plugins.pitest.android)
}

val androidRootDir: File = rootProject.projectDir
val repoRootDir: File = androidRootDir.parentFile
private val androidKotlinSources = project.fileTree(androidRootDir) {
    include("**/*.kt")
    exclude("**/build/**", "**/.gradle/**", "**/.idea/**", "**/.kotlin/**")
}

fun Task.trackAndroidKotlinSources() {
    inputs.files(androidKotlinSources)
        .withPropertyName("androidKotlinSources")
        .withPathSensitivity(PathSensitivity.RELATIVE)
}

android {
    namespace = "com.dev.dockcore.sdui"
    compileSdk {
        version = release(37)
    }

    defaultConfig {
        minSdk = 26
        testInstrumentationRunner = "androidx.test.runner.AndroidJUnitRunner"
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_11
        targetCompatibility = JavaVersion.VERSION_11
    }

    buildFeatures {
        compose = true
    }

    sourceSets.getByName("test").resources.directories.add(
        rootProject.file("../contracts/sdui/v1").absolutePath
    )

    testOptions {
        unitTests.all { test ->
            test.systemProperty("dockcore.repoRoot", repoRootDir.absolutePath)
            test.trackAndroidKotlinSources()
        }
    }
}

pitest {
    pitestVersion.set(libs.versions.pitest)
    targetClasses.set(setOf("com.dev.dockcore.sdui.*"))
    jvmArgs.set(listOf("-Ddockcore.repoRoot=${repoRootDir.absolutePath}"))
    threads.set(1)
    outputFormats.set(setOf("XML", "HTML"))
    timestampedReports.set(false)
}

tasks.withType<PitestTask>().configureEach {
    trackAndroidKotlinSources()
}

dependencies {
    implementation(project(":core-common"))

    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.material3)
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.ui.graphics)
    implementation(libs.androidx.compose.ui.tooling.preview)
    api(libs.kotlinx.serialization.json)

    debugImplementation(libs.androidx.compose.ui.tooling)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)
    testImplementation(libs.kotlin.compiler.embeddable)
    testImplementation(libs.kotlin.reflect)
}
