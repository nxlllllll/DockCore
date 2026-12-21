// Run with JDK 25 and Gradle's bundled Groovy. No Android SDK or dependency download.
import java.nio.file.Files
import javax.tools.ToolProvider
import java.util.zip.ZipEntry
import java.util.zip.ZipOutputStream

def loader = new GroovyClassLoader(getClass().classLoader)
loader.parseClass(new File(args[0]))
def pit = loader.loadClass('PitEvidence')
def work = Files.createTempDirectory('pit-evidence-').toFile()
def write = { path, text ->
    def f = new File(work, path)
    f.parentFile.mkdirs()
    f.setText(text, 'UTF-8')
    f
}
def rejects = { action ->
    try {
        action()
        assert false: 'Expected rejection'
    } catch (IllegalStateException | org.xml.sax.SAXParseException expected) {}
}

try {
    def main = 'android/app/src/main/java/demo'
    def file = "$main/Limit.java".toString()
    def test = 'android/app/src/test/java/demo/PolicyTests.kt'
    def added = "$main/Added.kt".toString()
    def removed = "$main/Removed.kt".toString()
    def orphan = 'android/app/src/test/java/demo/OrphanTest.kt'
    def contract = 'contracts/sdui/v1/nodes.json'
    for (side in ['base', 'head']) {
        write("$side/$file", 'package demo;\npublic class Limit { public static class Nested {} }')
        write("$side/$main/SduiApi.kt", 'package demo')
        write("$side/android/core-sdui/src/main/java/demo/SduiJson.kt", 'package demo')
    }
    write("base/$test", 'package demo\nval old = Limit()')
    write('index/base/app.json', groovy.json.JsonOutput.toJson([(test): [file]]))
    write("head/$added", 'package demo')
    write("base/$removed", 'package demo')
    write('changes', [test, added, removed, orphan].join('\n'))
    def changed = pit.plan(work, 'app', 'Changed')
    assert changed.base == [file, removed]
    assert changed.head == [added, file]
    assert changed.unmapped == [orphan]
    assert pit.plan(work, 'app', 'Full').head.size() == 3
    write('changes', contract)
    assert pit.plan(work, 'app', 'Changed').head == ["$main/SduiApi.kt".toString()]
    assert pit.plan(work, 'core-sdui', 'Changed').base.size() == 1
    assert pit.plan(work, 'core-common', 'Changed').head.empty
    write('changes', orphan)
    assert pit.plan(work, 'app', 'Changed') == [base: [], head: [], unmapped: [orphan]]
    rejects { pit.plan(work, 'app', 'Other') }

    def root = new File(work, 'head')
    def build = new File(root, 'android/app/build')
    def classes = new File(build, 'classes')
    classes.mkdirs()
    assert ToolProvider.systemJavaCompiler.run(null, null, null, '-d', classes.path, new File(root, file).path) == 0
    def jar = new File(build, 'runtime.jar')
    new ZipOutputStream(jar.newOutputStream()).withCloseable { out ->
        classes.eachFileRecurse { entry ->
            if (!entry.name.endsWith('.class')) return
            out.putNextEntry(new ZipEntry('demo/' + entry.name))
            out.write(entry.bytes)
            out.closeEntry()
        }
    }
    def targets = ['demo.Limit', 'demo.Limit$Nested']
    for (entry in [jar, classes]) {
        def resolved = pit.resolve(root, [file, added], build, [entry], 'demo')
        assert resolved.classes == targets
        assert resolved.code == [entry.absolutePath]
        assert resolved.missing == [added]
    }

    // The test only mentions a result and a helper. The converter is constructed inside a lambda.
    def tests = 'android/app/src/test/java/demo'
    def policy = "$tests/JsonResponseLimitTests.java".toString()
    def converter = "$main/LimitedJsonConverter.java".toString()
    def oldConverter = "$main/OldConverter.java".toString()
    def resultPath = "$main/AppResult.java".toString()
    def network = "$main/Network.java".toString()
    def changedTest = "$tests/ClientHelper.java".toString()
    write('changes', policy)
    for (side in ['base', 'head']) {
        def revision = new File(work, side)
        def output = new File(revision, 'android/app/build/compiled')
        output.mkdirs()
        def constructor = side == 'base' ? 'OldConverter' : 'LimitedJsonConverter'
        def inputs = [
            write("$side/$converter", 'package demo; class LimitedJsonConverter {}'),
            write("$side/$oldConverter", 'package demo; class OldConverter {}'),
            write("$side/$resultPath", 'package demo; class AppResult {}'),
            write("$side/$main/Unrelated.java", 'package demo; class Unrelated {}'),
            write("$side/$network", """package demo;
                class Network {
                    static void configure() { Runnable block = () -> new ${constructor}(); block.run(); }
                    static void configure(int ignored) { new Unrelated(); }
                }"""),
            write("$side/$changedTest", '''package demo;
                class ClientHelper {
                    static void call() { Network.configure(); loop(); }
                    static void loop() { call(); }
                }'''),
            write("$side/$policy", '''package demo;
                class JsonResponseLimitTests { void check() { new AppResult(); ClientHelper.call(); } }''')
        ]
        String[] argsForCompiler = ['-d', output.path] + inputs*.path
        assert ToolProvider.systemJavaCompiler.run(null, null, null, argsForCompiler) == 0
        def links = pit.dependencies(revision, 'app', [policy, changedTest], [output], 'demo')
        def expected = side == 'base' ? oldConverter : converter
        assert links[policy] == [resultPath, expected, network].sort()
        assert links[changedTest] == [expected, network].sort()
        pit.save(new File(work, "index/$side/app.json"), links)
    }
    def union = [converter, oldConverter, resultPath, network].sort()
    assert pit.plan(work, 'app', 'Changed') == [base: union, head: union, unmapped: []]
    // Incomplete bytecode must remain visible even with a matching name in the source.
    write('index/head/app.json', '{}')
    assert pit.plan(work, 'app', 'Changed').unmapped == [policy]
    assert new File(root, policy).delete()
    def deletedTest = pit.plan(work, 'app', 'Changed')
    assert deletedTest.base == [oldConverter, resultPath, network].sort()
    assert deletedTest.head == deletedTest.base
    assert deletedTest.unmapped.empty

    def suite = write('tests/TEST-Example.xml',
        '<testsuite skipped="0" errors="0" failures="0"><testcase/></testsuite>')
    assert pit.baseline(suite.parentFile) == 1
    suite.text = '<testsuite skipped="1" failures="0" errors="0"><testcase/></testsuite>'
    rejects { pit.baseline(suite.parentFile) }
    def xml = write('mutations.xml', '<mutations><mutation><mutatedClass>demo.Limit</mutatedClass></mutation></mutations>')
    def result = pit.inspect(xml, targets)
    assert result.status == 'Complete' && result.count == 1 && result.sha256.size() == 64
    rejects { pit.inspect(xml, []) }
    xml.text = '<mutations/>'
    assert pit.inspect(xml, targets).status == 'Empty'
    xml.text = '<!DOCTYPE mutations><mutations/>'
    rejects { pit.inspect(xml, targets) }

    def run = [files: [file], runtime: '25', status: 'Complete']
    assert pit.compareRuns(run, run, changed).status == 'Partial'
    def pair = [base: [file], head: [file], unmapped: []]
    assert pit.compareRuns(run, run, pair).status == 'Complete'
    assert pit.compareRuns(run, run + [missing: [file]], pair).status == 'Partial'
    assert pit.compareRuns(run, run + [files: []], pair).status == 'Partial'
    assert pit.compareRuns(run, run + [runtime: '21'], pair).status == 'Incompatible'
    println 'PIT selection, class resolution, baseline, report and pair checks passed'
} finally {
    assert work.deleteDir()
}
