import java.io.*;
import java.nio.file.*;
import java.util.*;
import java.util.stream.*;
import javax.lang.model.element.Modifier;
import javax.tools.*;
import com.sun.source.tree.*;
import com.sun.source.util.*;

class SourceInventory {
    static void row(String kind, String... fields) {
        System.out.println(kind + "\t" + Arrays.stream(fields)
            .map(s -> s.replaceAll("\\s+", " ").trim()).collect(Collectors.joining("\t")));
    }

    public static void main(String[] args) throws Exception {
        Path root = Path.of(args[0]);
        Path src = root.resolve("jOOQ/src/main/java/org/jooq");
        List<Path> paths = new ArrayList<>();
        for (Path dir : List.of(src, src.resolve("impl"))) {
            try (var stream = Files.list(dir)) { paths.addAll(stream.filter(p -> p.toString().endsWith(".java")).toList()); }
        }
        try (var stream = Files.walk(src.resolve("util"))) {
            paths.addAll(stream.filter(p -> p.toString().endsWith("DSL.java")).toList());
        }
        Collections.sort(paths);
        JavaCompiler compiler = ToolProvider.getSystemJavaCompiler();
        try (StandardJavaFileManager manager = compiler.getStandardFileManager(null,null,null)) {
            var task = (JavacTask)compiler.getTask(null,manager,null,List.of("-proc:none"),null,
                    manager.getJavaFileObjectsFromPaths(paths));
            for (CompilationUnitTree unit : task.parse()) {
                Path path = Path.of(unit.getSourceFile().toUri());
                String file = root.relativize(path).toString();
                String packageName = unit.getPackageName().toString();
                boolean publicDir = packageName.equals("org.jooq");
                for (Tree decl : unit.getTypeDecls()) {
                    if (!(decl instanceof ClassTree top)) continue;
                    String name = top.getSimpleName().toString();
                    if (name.isEmpty()) continue;
                    String owner = packageName + "." + name;
                    row("class",file,owner,top.getKind().name(),String.join(" ", top.getModifiers().getFlags().stream().map(Object::toString).toList()));
                    if(name.equals("QOM")) {
                        for(Tree child:top.getMembers())
                            if (child instanceof ClassTree nested && nested.getKind()==Tree.Kind.INTERFACE && nested.getModifiers().getFlags().contains(Modifier.PUBLIC))
                                row("qom",file,nested.getSimpleName().toString());
                    }
                    if (packageName.equals("org.jooq.impl")) {
                        new TreeScanner<Void,String>() {
                            public Void visitClass(ClassTree c,String enclosing) {
                                return super.visitClass(c,enclosing.isEmpty()?c.getSimpleName().toString():enclosing+"."+c.getSimpleName());
                            }
                            public Void visitMethod(MethodTree method,String enclosing) {
                                if (method.getName().contentEquals("accept") && method.getParameters().size()==1
                                    && method.getParameters().getFirst().getType().toString().startsWith("Context<"))
                                    row("renderer",file,enclosing);
                                return null;
                            }
                        }.scan(top,"");
                    }
                    for (Tree member : top.getMembers()) {
                        if (!(member instanceof MethodTree method) || method.getReturnType()==null) continue;
                        var mods = method.getModifiers().getFlags();
                        if (!(publicDir && top.getModifiers().getFlags().contains(Modifier.PUBLIC) &&
                               (mods.contains(Modifier.PUBLIC) || (top.getKind()==Tree.Kind.INTERFACE && !mods.contains(Modifier.PRIVATE))))) {
                            if (!name.endsWith("DSL") || !mods.containsAll(List.of(Modifier.PUBLIC,Modifier.STATIC))) continue;
                        }
                        String generic=method.getTypeParameters().stream().map(Object::toString).collect(Collectors.joining(", "));
                        String parameters=method.getParameters().stream().map(v->{
                            String type=v.getType().toString().replaceAll("@(?:[\\w.]+)(?:\\([^)]*\\))?\\s*","");
                            if (v.toString().contains("...")) type=type.replaceFirst("\\[\\]$","...");
                            return type + " " + v.getName();
                        }).collect(Collectors.joining(", "));
                        String signature=(generic.isEmpty()?"":"<"+generic+"> ")+method.getReturnType()+" "+method.getName()+"("+parameters+")";
                        if(!method.getThrows().isEmpty()) signature+=" throws "+method.getThrows().stream().map(Object::toString).collect(Collectors.joining(", "));
                        row("method",file,owner,method.getName().toString(),signature);
                    }
                }
            }
        }
    }
}
