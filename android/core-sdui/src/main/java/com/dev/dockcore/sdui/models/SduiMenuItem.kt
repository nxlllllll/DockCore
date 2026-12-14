package com.dev.dockcore.sdui.models

import com.dev.dockcore.sdui.actions.SduiAction
import com.dev.dockcore.sdui.enums.SduiMenuTone
import kotlinx.serialization.Serializable

@Serializable
data class SduiMenuItem(
    val label: String,
    val icon: SduiIcon? = null,
    val tone: SduiMenuTone = SduiMenuTone.Neutral,
    val action: SduiAction,
)
