package com.dev.dockcore.sdui.infrastructure

import java.io.File

internal object RepositoryPaths {
    private const val REPO_ROOT_PROPERTY: String = "dockcore.repoRoot"

    val root: File by lazy {
        val rawPath: String = checkNotNull(value = System.getProperty(REPO_ROOT_PROPERTY)) {
            "Missing '$REPO_ROOT_PROPERTY' system property."
        }
        File(rawPath)
    }

    val androidDirectory: File by lazy {
        File(root, "android")
    }

    val contractsV1Directory: File by lazy {
        File(root, "contracts/sdui/v1")
    }
}
