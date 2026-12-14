import java.io.File
import org.gradle.api.tasks.PathSensitivity

plugins {
    alias(libs.plugins.android.library)
    alias(libs.plugins.kotlin.compose)
    alias(libs.plugins.kotlin.serialization)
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

    val androidRootDir: File = rootProject.projectDir
    val repoRootDir: File = androidRootDir.parentFile
    val contractsV1Dir: File = repoRootDir.resolve("contracts/sdui/v1")
    val androidKotlinSources = project.fileTree(androidRootDir) {
        include("**/*.kt")
        exclude("**/build/**", "**/.gradle/**", "**/.idea/**", "**/.kotlin/**")
    }

    testOptions {
        unitTests.all { test ->
            test.systemProperty("dockcore.repoRoot", repoRootDir.absolutePath)
            test.inputs.dir(contractsV1Dir)
                .withPropertyName("sduiContractsV1")
                .withPathSensitivity(PathSensitivity.RELATIVE)
            test.inputs.files(androidKotlinSources)
                .withPropertyName("androidKotlinSources")
                .withPathSensitivity(PathSensitivity.RELATIVE)
        }
    }
}

dependencies {
    implementation(platform(libs.androidx.compose.bom))
    implementation(libs.androidx.compose.material3)
    implementation(libs.androidx.compose.ui)
    implementation(libs.androidx.compose.ui.graphics)
    implementation(libs.androidx.compose.ui.tooling.preview)
    implementation(libs.kotlinx.serialization.json)

    debugImplementation(libs.androidx.compose.ui.tooling)

    testImplementation(libs.junit)
    testImplementation(libs.kotlinx.coroutines.test)
    testImplementation(libs.kotlin.compiler.embeddable)
    testImplementation(libs.kotlin.reflect)
}
