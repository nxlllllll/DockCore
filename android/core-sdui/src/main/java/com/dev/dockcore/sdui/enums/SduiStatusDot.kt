package com.dev.dockcore.sdui.enums

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

@Serializable
enum class SduiStatusDot {
    @SerialName("ok")
    Ok,

    @SerialName("warn")
    Warn,

    @SerialName("error")
    Error,

    @SerialName("offline")
    Offline,
}
