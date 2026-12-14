package com.dev.dockcore.sdui.models

import com.dev.dockcore.sdui.enums.SduiTone
import kotlinx.serialization.Serializable

@Serializable
data class SduiBadge(
    val label: String,
    val tone: SduiTone = SduiTone.Neutral,
    val showDot: Boolean = false,
)
