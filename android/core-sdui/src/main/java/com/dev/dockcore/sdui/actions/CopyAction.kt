package com.dev.dockcore.sdui.actions

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("copy")
data class CopyAction(
    val value: String,
    val toast: String? = null,
) : SduiAction
