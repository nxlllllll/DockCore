package com.dev.dockcore.sdui.actions

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
@SerialName("open_url")
data class OpenUrlAction(val url: String) : SduiAction
