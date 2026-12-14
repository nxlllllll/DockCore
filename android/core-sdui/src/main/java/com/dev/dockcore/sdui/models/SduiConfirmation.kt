package com.dev.dockcore.sdui.models

import com.dev.dockcore.sdui.enums.SduiTone
import kotlinx.serialization.Serializable

@Serializable
data class SduiConfirmation(
    val title: String,
    val subtitle: String? = null,
    val message: String,
    val tone: SduiTone = SduiTone.Warn,
    val summary: List<SduiSummaryItem>? = null,
    val requireInput: String? = null,
    val inputHint: String? = null,
    val confirmLabel: String,
    val cancelLabel: String,
)
