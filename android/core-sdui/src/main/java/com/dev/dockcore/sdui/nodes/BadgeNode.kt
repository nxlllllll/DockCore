package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.enums.SduiTone
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("badge")
data class BadgeNode(
    val label: String,
    val tone: SduiTone? = null,
    val showDot: Boolean? = null,
) : UiNode
