-- Ejerce: pila LIFO de 8 palabras de 8 bits en registros con puntero, push/pop, tope leido de forma sincrona y bandera de error por desborde.
library ieee;
use ieee.std_logic_1164.all;
use ieee.numeric_std.all;

entity rm_stack8x8 is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    push  : in  std_logic;
    pop   : in  std_logic;
    din   : in  std_logic_vector(7 downto 0);
    top   : out std_logic_vector(7 downto 0);
    depth : out unsigned(3 downto 0);
    error : out std_logic
  );
end entity rm_stack8x8;

architecture rtl of rm_stack8x8 is
  type stack_t is array (0 to 7) of std_logic_vector(7 downto 0);
  signal mem : stack_t := (others => (others => '0'));
  signal sp  : unsigned(3 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        sp    <= (others => '0');
        error <= '0';
        top   <= (others => '0');
      elsif push = '1' then
        if sp = 8 then
          error <= '1';
        else
          mem(to_integer(sp(2 downto 0))) <= din;
          top <= din;
          sp  <= sp + 1;
        end if;
      elsif pop = '1' then
        if sp = 0 then
          error <= '1';
        else
          sp <= sp - 1;
          if sp >= 2 then
            top <= mem(to_integer(sp - 2));
          else
            top <= (others => '0');
          end if;
        end if;
      end if;
    end if;
  end process;

  depth <= sp;
end architecture rtl;
