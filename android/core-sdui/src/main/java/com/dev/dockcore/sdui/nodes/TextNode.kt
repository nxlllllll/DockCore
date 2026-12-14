package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.enums.SduiTextStyle
import com.dev.dockcore.sdui.enums.SduiTone
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("text")
data class TextNode(
    val value: String,
    val style: SduiTextStyle? = null,
    val tone: SduiTone? = null,
) : UiNode
