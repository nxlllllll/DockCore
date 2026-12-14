package com.dev.dockcore.sdui.models

import kotlinx.serialization.Serializable

@Serializable
data class SduiIcon(
    val url: String? = null,
    val fallback: String,
    val tintable: Boolean = true,
)
