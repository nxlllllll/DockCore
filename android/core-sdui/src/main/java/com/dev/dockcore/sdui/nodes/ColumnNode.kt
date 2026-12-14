package com.dev.dockcore.sdui.nodes

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("column")
data class ColumnNode(
    val spacing: Int? = null,
    val children: List<UiNode> = emptyList(),
) : UiNode
