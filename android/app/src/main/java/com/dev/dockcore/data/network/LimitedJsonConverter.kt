package com.dev.dockcore.data.network

import io.ktor.serialization.ContentConvertException
import io.ktor.serialization.ContentConverter
import io.ktor.util.reflect.TypeInfo
import io.ktor.utils.io.ByteReadChannel
import io.ktor.utils.io.readBuffer
import java.nio.charset.Charset
import kotlinx.io.Buffer

internal class LimitedJsonConverter(
    private val delegate: ContentConverter,
    private val maxBytes: Long
) : ContentConverter by delegate {
    override suspend fun deserialize(charset: Charset, typeInfo: TypeInfo, content: ByteReadChannel): Any? {
        val buffer: Buffer = content.readBuffer(max = maxBytes + 1)
        if (buffer.size > maxBytes)
            throw ContentConvertException(message = "JSON response exceeds the size limit.")

        content.closedCause?.let { throw it }
        return delegate.deserialize(charset = charset, typeInfo = typeInfo, content = ByteReadChannel(source = buffer))
    }
}
