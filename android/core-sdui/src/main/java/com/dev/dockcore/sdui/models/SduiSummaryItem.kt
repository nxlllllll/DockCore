package com.dev.dockcore.sdui.models

import kotlinx.serialization.Serializable

@Serializable
data class SduiSummaryItem(
    val label: String,
    val value: String,
)
