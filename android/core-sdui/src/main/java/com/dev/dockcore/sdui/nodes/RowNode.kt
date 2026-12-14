package com.dev.dockcore.sdui.nodes

import com.dev.dockcore.sdui.enums.SduiRowAlign
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("row")
data class RowNode(
    val spacing: Int? = null,
    val align: SduiRowAlign? = null,
    val children: List<UiNode> = emptyList(),
) : UiNode
