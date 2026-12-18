package com.dev.dockcore

import android.content.Context
import androidx.test.platform.app.InstrumentationRegistry
import coil3.ImageLoader
import coil3.request.CachePolicy
import coil3.request.ImageRequest
import coil3.request.ImageResult
import coil3.request.SuccessResult
import com.dev.dockcore.data.network.ControlPlaneApi
import com.dev.dockcore.data.network.RemoteAssets
import io.ktor.client.HttpClient
import io.ktor.client.engine.mock.MockEngine
import io.ktor.client.engine.mock.respond
import io.ktor.http.HttpHeaders
import io.ktor.http.headersOf
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import org.koin.core.KoinApplication
import org.koin.core.qualifier.qualifier
import org.koin.dsl.koinApplication
import org.koin.dsl.module
import org.koin.dsl.onClose

class ImageLoaderTests {
    @Test
    fun loadsSvgOnlyThroughRemoteAssets() = runBlocking {
        val context: Context = InstrumentationRegistry.getInstrumentation().targetContext
        val url: String = "https://assets.example.org/icon.svg"
        val api: MockEngine = svgEngine()
        val assets: MockEngine = svgEngine()
        val app: KoinApplication = koinApplication {
            modules(module {
                single(qualifier = qualifier<ControlPlaneApi>()) { HttpClient(api) }.onClose { it?.close() }
                single(qualifier = qualifier<RemoteAssets>()) { HttpClient(assets) }.onClose { it?.close() }
            })
        }
        try {
            val loader: ImageLoader = app.koin.createImageLoader(context = context)
            try {
                val request: ImageRequest = ImageRequest.Builder(context)
                    .data(url)
                    .memoryCachePolicy(CachePolicy.DISABLED)
                    .diskCachePolicy(CachePolicy.DISABLED)
                    .build()
                val result: ImageResult = loader.execute(request)
                assertEquals(0, api.requestHistory.size)
                assertEquals(url, assets.requestHistory.single().url.toString())
                assertTrue(result is SuccessResult)
            } finally {
                loader.shutdown()
            }
        } finally {
            app.close()
            api.close()
            assets.close()
        }
    }

    private fun svgEngine(): MockEngine = MockEngine {
        respond(
            content = """<svg xmlns="http://www.w3.org/2000/svg" width="8" height="8"><circle r="4"/></svg>""",
            headers = headersOf(HttpHeaders.ContentType, "image/svg+xml")
        )
    }
}
