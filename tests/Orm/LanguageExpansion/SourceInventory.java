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

    static void method(String kind, String file, String owner, MethodTree method) {
        String generic=method.getTypeParameters().stream().map(Object::toString).collect(Collectors.joining(", "));
        String parameters=method.getParameters().stream().map(v->{
            String type=v.getType().toString().replaceAll("@(?:[\\w.]+)(?:\\([^)]*\\))?\\s*","");
            if (v.toString().contains("...")) type=type.replaceFirst("\\[\\]$","...");
            return type + " " + v.getName();
        }).collect(Collectors.joining(", "));
        String signature=(generic.isEmpty()?"":"<"+generic+"> ")+method.getReturnType()+" "+method.getName()+"("+parameters+")";
        if(!method.getThrows().isEmpty()) signature+=" throws "+method.getThrows().stream().map(Object::toString).collect(Collectors.joining(", "));
        row(kind, file, owner, method.getName().toString(), signature);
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
                    if (publicDir && top.getModifiers().getFlags().contains(Modifier.PUBLIC)) {
                        var bases = new ArrayList<String>();
                        if (top.getExtendsClause() != null) bases.add(top.getExtendsClause().toString());
                        top.getImplementsClause().stream().map(Object::toString).forEach(bases::add);
                        var constants = new ArrayList<String>();
                        for (Tree item : top.getMembers()) {
                            if (top.getKind() == Tree.Kind.ENUM && item instanceof VariableTree value &&
                                value.getInitializer() instanceof NewClassTree && value.getType().toString().equals(name))
                                constants.add(value.getName().toString());
                            if (top.getKind() == Tree.Kind.ANNOTATION_TYPE && item instanceof MethodTree attribute)
                                method("annotation-member", file, owner, attribute);
                        }
                        row("public-type", file, owner, top.getKind().name(),
                            top.getTypeParameters().stream().map(Object::toString).collect(Collectors.joining("|")),
                            String.join("|", bases), String.join("|", constants));
                    }
                    if (owner.equals("org.jooq.impl.QOM")) {
                        for (Tree member : top.getMembers()) {
                            if (!(member instanceof ClassTree nested) || nested.getKind() != Tree.Kind.INTERFACE) continue;
                            String child = nested.getSimpleName().toString();
                            boolean exported = nested.getModifiers().getFlags().contains(Modifier.PUBLIC);
                            if (exported) row("qom", file, child);
                            row("qom-type", file, owner + "." + child, exported ? "public" : "internal",
                                nested.getTypeParameters().stream().map(Object::toString).collect(Collectors.joining("|")),
                                nested.getImplementsClause().stream().map(Object::toString).collect(Collectors.joining("|")));
                            for (Tree item : nested.getMembers()) {
                                if (item instanceof MethodTree declaration && declaration.getReturnType() != null &&
                                    !declaration.getModifiers().getFlags().contains(Modifier.PRIVATE))
                                    method("qom-method", file, owner + "." + child, declaration);
                            }
                        }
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
                        method("method", file, owner, method);
                    }
                }
            }
        }
    }
}
