package com.dev.dockcore.sdui.nodes

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("key_value")
data class KeyValueNode(
    val label: String,
    val value: String,
    val monospace: Boolean = false,
    val copyable: Boolean = false,
) : UiNode
